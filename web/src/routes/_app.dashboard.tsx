import { createFileRoute, Link } from "@tanstack/react-router";
import { useMutation, useQueries, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { ArrowRight, Check, CircleCheck } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ErrorAlert } from "@/components/app/common";
import { ChildAvatar, Panel, StatusPill } from "@/components/app/kit";
import { LinhaAprovacao } from "@/components/app/LinhaAprovacao";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import {
  aprovarExecucao,
  cicloAtual,
  errMsg,
  formatBRL,
  formatDate,
  historicoExecucoes,
  type ExecucaoHistorico,
  listarFilhos,
  listarPendentes,
  rejeitarExecucao,
  type CicloAtual,
  type ExecucaoPendente,
  type Filho,
} from "@/lib/api";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/_app/dashboard")({
  head: () => ({
    meta: [
      { title: "Dashboard da Família — MesadApp" },
      {
        name: "description",
        content:
          "O que aguarda sua aprovação, quanto cada filho recebe no ciclo e quem está com dívida.",
      },
      { property: "og:title", content: "Dashboard da Família — MesadApp" },
      {
        property: "og:description",
        content:
          "O que aguarda sua aprovação, quanto cada filho recebe no ciclo e quem está com dívida.",
      },
    ],
  }),
  component: DashboardPage,
});

const VISIVEIS = 5;

function DashboardPage() {
  const qc = useQueryClient();
  const filhos = useQuery({ queryKey: ["filhos"], queryFn: listarFilhos });
  const pendentes = useQuery({ queryKey: ["pendentes"], queryFn: listarPendentes });
  const atividade = useQuery({
    queryKey: ["historico", "recentes"],
    queryFn: () => historicoExecucoes({ limite: 8 }),
  });
  const ciclos = useQueries({
    queries: (filhos.data ?? []).map((f) => ({
      queryKey: ["ciclo-atual", f.id],
      queryFn: () => cicloAtual(f.id),
      retry: false,
    })),
  });

  const decidir = useMutation({
    mutationFn: ({ id, ok }: { id: string; ok: boolean }) =>
      ok ? aprovarExecucao(id) : rejeitarExecucao(id),
    onSuccess: (_, v) => {
      toast.success(v.ok ? "Execução aprovada." : "Execução rejeitada.");
      qc.invalidateQueries({ queryKey: ["pendentes"] });
      qc.invalidateQueries({ queryKey: ["historico"] });
      qc.invalidateQueries({ queryKey: ["ciclo-atual"] });
    },
    onError: (e) => toast.error(errMsg(e)),
  });

  const lista = filhos.data ?? [];
  const cicloDe = (i: number): CicloAtual | undefined => ciclos[i]?.data;
  const carregandoCiclos = filhos.isPending || ciclos.some((c) => c.isPending);

  const somaCiclos = (
    campo: keyof Pick<CicloAtual, "mesadaBase" | "somaBonus" | "somaMultas" | "valorFinalPrevisto">,
  ) => ciclos.reduce((s, c) => s + (c.data?.[campo] ?? 0), 0);
  const devedores = lista.filter((f) => f.saldoDevedorAcumulado > 0);
  const dividaTotal = devedores.reduce((s, f) => s + f.saldoDevedorAcumulado, 0);

  return (
    <>
      <PageHeader
        title="Dashboard da Família"
        description="O que depende de você hoje e como está a mesada de cada filho."
      />

      {filhos.isError && (
        <ErrorAlert title="Não foi possível carregar os filhos" error={filhos.error} />
      )}

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1.7fr)_minmax(0,1fr)]">
        <Aprovacoes
          pendentes={pendentes.data}
          pending={pendentes.isPending}
          error={pendentes.isError ? pendentes.error : null}
          busyId={decidir.isPending ? (decidir.variables?.id ?? null) : null}
          onDecidir={(id, ok) => decidir.mutate({ id, ok })}
        />

        <div className="grid content-start gap-6">
          <Panel title="Mesada prevista no ciclo">
            <div className="px-5 pb-5">
              {carregandoCiclos ? (
                <Skeleton className="h-9 w-40" />
              ) : lista.length === 0 ? (
                <p className="text-sm text-muted-foreground">
                  Cadastre um filho para ver a mesada prevista.
                </p>
              ) : (
                <>
                  <div className="font-display text-3xl font-bold tabular-nums tracking-tight">
                    {formatBRL(somaCiclos("valorFinalPrevisto"))}
                  </div>
                  <dl className="mt-4 grid gap-2 text-sm">
                    <Linha rotulo="Mesada base" valor={formatBRL(somaCiclos("mesadaBase"))} />
                    <Linha rotulo="Bônus" valor={`+ ${formatBRL(somaCiclos("somaBonus"))}`} />
                    <Linha rotulo="Multas" valor={`− ${formatBRL(somaCiclos("somaMultas"))}`} />
                  </dl>
                </>
              )}
            </div>
          </Panel>

          <Panel title="Dívida da família">
            <div className="px-5 pb-5">
              {filhos.isPending ? (
                <Skeleton className="h-9 w-32" />
              ) : devedores.length === 0 ? (
                <p className="flex items-center gap-2 text-sm text-muted-foreground">
                  <CircleCheck className="size-4 text-success" /> Ninguém está devendo.
                </p>
              ) : (
                <>
                  <div className="font-display text-3xl font-bold tabular-nums tracking-tight text-destructive">
                    {formatBRL(dividaTotal)}
                  </div>
                  <ul className="mt-4 grid gap-2 text-sm">
                    {devedores.map((f) => (
                      <li key={f.id} className="flex items-center justify-between gap-3">
                        <span className="truncate">{f.apelido || f.nome}</span>
                        <span className="font-medium tabular-nums text-destructive">
                          {formatBRL(f.saldoDevedorAcumulado)}
                        </span>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>
          </Panel>

          <AtividadeRecente
            itens={atividade.data}
            pending={atividade.isPending}
            error={atividade.isError ? atividade.error : null}
          />
        </div>
      </div>

      <TabelaFilhos
        filhos={lista}
        pending={filhos.isPending}
        cicloDe={cicloDe}
        cicloPendente={(i) => ciclos[i]?.isPending ?? true}
      />
    </>
  );
}

const SITUACAO: Record<
  ExecucaoHistorico["statusAprovacao"],
  { texto: string; tom: "neutral" | "info" | "ok" | "warn" | "danger" }
> = {
  Pendente: { texto: "Aguardando aprovação", tom: "warn" },
  Aprovado: { texto: "Aprovada", tom: "ok" },
  Rejeitado: { texto: "Rejeitada", tom: "danger" },
  NaoAplicavel: { texto: "Registrada", tom: "neutral" },
};

function AtividadeRecente({
  itens,
  pending,
  error,
}: {
  itens: ExecucaoHistorico[] | undefined;
  pending: boolean;
  error: unknown;
}) {
  return (
    <Panel title="Atividade recente">
      {error ? (
        <p className="px-5 pb-5 text-sm text-destructive">{errMsg(error)}</p>
      ) : pending ? (
        <div className="grid gap-2 px-5 pb-5">
          {Array.from({ length: 4 }).map((_, i) => (
            <Skeleton key={i} className="h-9" />
          ))}
        </div>
      ) : !itens || itens.length === 0 ? (
        <p className="px-5 pb-5 text-sm text-muted-foreground">
          Quando seus filhos registrarem tarefas, elas aparecem aqui.
        </p>
      ) : (
        <ul className="divide-y border-t">
          {itens.map((e) => {
            const sit = SITUACAO[e.statusAprovacao];
            return (
              <li key={e.id} className="flex items-start gap-3 px-5 py-3 text-sm">
                <ChildAvatar name={e.nomeFilho ?? "?"} className="mt-0.5 size-7 text-xs" />
                <div className="min-w-0 flex-1">
                  <div className="font-medium">{e.nomeTarefa ?? "Tarefa removida"}</div>
                  <div className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-muted-foreground">
                    <span>
                      {e.nomeFilho ?? "Filho removido"} · {formatDate(e.dataExecucao)}
                    </span>
                    <StatusPill tone={sit.tom}>{sit.texto}</StatusPill>
                  </div>
                </div>
                {e.valorCalculado != null && (
                  <span className="font-medium tabular-nums">{formatBRL(e.valorCalculado)}</span>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </Panel>
  );
}

function Linha({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div className="flex items-center justify-between gap-3">
      <dt className="text-muted-foreground">{rotulo}</dt>
      <dd className="font-medium tabular-nums">{valor}</dd>
    </div>
  );
}

function Aprovacoes({
  pendentes,
  pending,
  error,
  busyId,
  onDecidir,
}: {
  pendentes: ExecucaoPendente[] | undefined;
  pending: boolean;
  error: unknown;
  busyId: string | null;
  onDecidir: (id: string, ok: boolean) => void;
}) {
  const total = pendentes?.reduce((s, e) => s + (e.valorCalculado ?? 0), 0) ?? 0;
  const itens = pendentes?.slice(0, VISIVEIS) ?? [];
  const resto = (pendentes?.length ?? 0) - itens.length;

  return (
    <Panel
      title="Aguardando aprovação"
      aside={
        pendentes && pendentes.length > 0 ? (
          <span className="text-sm text-muted-foreground">
            <span className="font-semibold tabular-nums text-foreground">{pendentes.length}</span>{" "}
            {pendentes.length === 1 ? "execução" : "execuções"} · {formatBRL(total)}
          </span>
        ) : undefined
      }
    >
      {error ? (
        <div className="px-5 pb-5">
          <ErrorAlert title="Não foi possível carregar as aprovações" error={error} />
        </div>
      ) : pending ? (
        <div className="grid gap-px px-5 pb-5">
          {Array.from({ length: 3 }).map((_, i) => (
            <Skeleton key={i} className="h-14 rounded-lg" />
          ))}
        </div>
      ) : itens.length === 0 ? (
        <div className="flex flex-col items-center px-6 pb-10 pt-6 text-center">
          <span className="grid size-11 place-items-center rounded-full bg-success-soft text-success">
            <Check className="size-5" />
          </span>
          <p className="mt-3 font-medium">Tudo em dia</p>
          <p className="mt-1 max-w-xs text-sm text-muted-foreground">
            Quando um filho registrar uma tarefa, ela aparece aqui para você aprovar ou rejeitar.
          </p>
        </div>
      ) : (
        <>
          <ul className="divide-y border-t">
            {itens.map((e) => (
              <LinhaAprovacao key={e.id} e={e} busy={busyId === e.id} onDecidir={onDecidir} />
            ))}
          </ul>
          <footer className="flex items-center justify-between gap-3 border-t px-5 py-3 text-sm">
            <span className="text-muted-foreground">
              {resto > 0 ? `Mais ${resto} na fila.` : "Fila completa."}
            </span>
            <Link
              to="/aprovacoes"
              className="flex items-center gap-1 font-medium text-primary hover:underline"
            >
              Abrir aprovações <ArrowRight className="size-4" />
            </Link>
          </footer>
        </>
      )}
    </Panel>
  );
}

function TabelaFilhos({
  filhos,
  pending,
  cicloDe,
  cicloPendente,
}: {
  filhos: Filho[];
  pending: boolean;
  cicloDe: (i: number) => CicloAtual | undefined;
  cicloPendente: (i: number) => boolean;
}) {
  return (
    <Panel
      title="Filhos neste ciclo"
      className="mt-6"
      aside={
        <Link
          to="/filhos"
          className="flex items-center gap-1 text-sm font-medium text-primary hover:underline"
        >
          Gerir filhos <ArrowRight className="size-4" />
        </Link>
      }
    >
      {pending ? (
        <div className="grid gap-2 px-5 pb-5">
          {Array.from({ length: 3 }).map((_, i) => (
            <Skeleton key={i} className="h-12 rounded-lg" />
          ))}
        </div>
      ) : filhos.length === 0 ? (
        <div className="border-t px-6 py-10 text-center">
          <p className="font-medium">Nenhum filho cadastrado ainda</p>
          <p className="mt-1 text-sm text-muted-foreground">
            Cadastre o primeiro filho para acompanhar a mesada dele aqui.
          </p>
          <Button asChild size="sm" className="mt-4">
            <Link to="/filhos">Cadastrar filho</Link>
          </Button>
        </div>
      ) : (
        <>
          <ul className="divide-y border-t sm:hidden">
            {filhos.map((f, i) => {
              const c = cicloDe(i);
              const carregando = cicloPendente(i);
              const nome = f.apelido || f.nome;
              const devedor = f.saldoDevedorAcumulado > 0;
              return (
                <li key={f.id} className="px-5 py-4">
                  <div className="flex items-center gap-3">
                    <ChildAvatar name={nome} />
                    <div className="min-w-0 flex-1">
                      <div className="truncate font-medium">{nome}</div>
                      <div className="text-xs text-muted-foreground">
                        {c
                          ? `${formatDate(c.dataInicio)} – ${formatDate(c.dataFim)}`
                          : `Ciclo ${f.cicloFechamento.toLowerCase()}`}
                      </div>
                    </div>
                    <div className="text-right">
                      <div className="text-xs text-muted-foreground">Previsto</div>
                      <div className="font-semibold tabular-nums">
                        {carregando ? (
                          <Skeleton className="ml-auto h-4 w-16" />
                        ) : c ? (
                          formatBRL(c.valorFinalPrevisto)
                        ) : (
                          "—"
                        )}
                      </div>
                    </div>
                  </div>
                  <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
                    <Linha rotulo="Base" valor={c ? formatBRL(c.mesadaBase) : "—"} />
                    <Linha rotulo="Bônus" valor={c ? `+ ${formatBRL(c.somaBonus)}` : "—"} />
                    <Linha rotulo="Multas" valor={c ? `− ${formatBRL(c.somaMultas)}` : "—"} />
                    <div className="flex items-center justify-between gap-3">
                      <dt className="text-muted-foreground">Dívida</dt>
                      <dd className={cn("font-medium tabular-nums", devedor && "text-destructive")}>
                        {devedor ? formatBRL(f.saldoDevedorAcumulado) : "Sem dívida"}
                      </dd>
                    </div>
                  </dl>
                </li>
              );
            })}
          </ul>
          <div className="hidden overflow-x-auto border-t sm:block">
            <table className="w-full min-w-[40rem] text-sm">
              <thead>
                <tr className="text-left text-xs text-muted-foreground">
                  <th scope="col" className="px-5 py-2.5 font-medium">
                    Filho
                  </th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">
                    Base
                  </th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">
                    Bônus
                  </th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">
                    Multas
                  </th>
                  <th scope="col" className="px-3 py-2.5 text-right font-medium">
                    Previsto
                  </th>
                  <th scope="col" className="px-5 py-2.5 text-right font-medium">
                    Dívida
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y border-t">
                {filhos.map((f, i) => {
                  const c = cicloDe(i);
                  const carregando = cicloPendente(i);
                  const nome = f.apelido || f.nome;
                  const num = (v: number | undefined, fmt: (n: number) => string) =>
                    carregando ? (
                      <Skeleton className="ml-auto h-4 w-16" />
                    ) : v == null ? (
                      <span className="text-muted-foreground">—</span>
                    ) : (
                      fmt(v)
                    );
                  return (
                    <tr key={f.id}>
                      <th scope="row" className="px-5 py-3 text-left font-normal">
                        <div className="flex items-center gap-3">
                          <ChildAvatar name={nome} />
                          <div className="min-w-0">
                            <div className="truncate font-medium">{nome}</div>
                            <div className="text-xs text-muted-foreground">
                              {c
                                ? `${formatDate(c.dataInicio)} – ${formatDate(c.dataFim)}`
                                : `Ciclo ${f.cicloFechamento.toLowerCase()}`}
                            </div>
                          </div>
                        </div>
                      </th>
                      <td className="px-3 py-3 text-right tabular-nums">
                        {num(c?.mesadaBase, formatBRL)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums">
                        {num(c?.somaBonus, (n) => `+ ${formatBRL(n)}`)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums">
                        {num(c?.somaMultas, (n) => `− ${formatBRL(n)}`)}
                      </td>
                      <td className="px-3 py-3 text-right font-semibold tabular-nums">
                        {num(c?.valorFinalPrevisto, formatBRL)}
                      </td>
                      <td
                        className={cn(
                          "px-5 py-3 text-right tabular-nums",
                          f.saldoDevedorAcumulado > 0
                            ? "font-medium text-destructive"
                            : "text-muted-foreground",
                        )}
                      >
                        {f.saldoDevedorAcumulado > 0
                          ? formatBRL(f.saldoDevedorAcumulado)
                          : "Sem dívida"}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </>
      )}
    </Panel>
  );
}
