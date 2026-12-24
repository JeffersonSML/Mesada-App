import { createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { toast } from "sonner";
import { CalendarCheck, Receipt } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ChildAvatar, Panel, StatusPill } from "@/components/app/kit";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { EmptyState, ErrorAlert, Field } from "@/components/app/common";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import {
  cicloAtual,
  errMsg,
  fecharCiclo,
  formatBRL,
  formatDate,
  historicoCiclos,
  listarFilhos,
} from "@/lib/api";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/_app/extrato")({
  head: () => ({
    meta: [
      { title: "Extrato e Histórico — MesadApp" },
      {
        name: "description",
        content: "Período em andamento e ciclos de mesada fechados de cada filho.",
      },
      { property: "og:title", content: "Extrato e Histórico — MesadApp" },
      {
        property: "og:description",
        content: "Período em andamento e ciclos de mesada fechados de cada filho.",
      },
    ],
  }),
  component: ExtratoPage,
});

function ExtratoPage() {
  const filhos = useQuery({ queryKey: ["filhos"], queryFn: listarFilhos });
  const [uid, setUid] = useState("");
  const [fechar, setFechar] = useState(false);
  useEffect(() => {
    if (!uid && filhos.data?.[0]) setUid(filhos.data[0].id);
  }, [filhos.data, uid]);

  const atual = useQuery({
    queryKey: ["ciclo-atual", uid],
    queryFn: () => cicloAtual(uid),
    enabled: !!uid,
  });
  const hist = useQuery({
    queryKey: ["ciclo-hist", uid],
    queryFn: () => historicoCiclos(uid),
    enabled: !!uid,
  });
  const lista = filhos.data ?? [];
  const filho = lista.find((f) => f.id === uid);
  const ciclosOrdenados = [...(hist.data ?? [])].sort((a, b) => b.dataFim.localeCompare(a.dataFim));

  return (
    <>
      <PageHeader
        title="Extrato e Histórico"
        description="Prévia do período em andamento e todos os ciclos já fechados, por filho."
        actions={
          <Button disabled={!uid || !atual.data} onClick={() => setFechar(true)}>
            <CalendarCheck className="size-4" /> Fechar ciclo
          </Button>
        }
      />
      {filhos.isError && (
        <ErrorAlert title="Não foi possível carregar os filhos" error={filhos.error} />
      )}
      {filhos.isPending ? (
        <Skeleton className="h-64 rounded-xl" />
      ) : lista.length === 0 ? (
        <EmptyState
          icon={Receipt}
          title="Nenhum filho cadastrado"
          text="Cadastre um filho para acompanhar o extrato."
        />
      ) : (
        <>
          <Tabs
            value={uid}
            onValueChange={setUid}
            className="-mx-1 mb-4 max-w-full overflow-x-auto p-1"
          >
            <TabsList>
              {lista.map((f) => (
                <TabsTrigger key={f.id} value={f.id} className="gap-2">
                  <ChildAvatar name={f.apelido || f.nome} className="size-6 text-xs" />
                  {f.apelido || f.nome}
                </TabsTrigger>
              ))}
            </TabsList>
          </Tabs>

          <div className="grid gap-6 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)]">
            <Panel
              title="Período em andamento"
              aside={
                atual.data && (
                  <span className="text-sm text-muted-foreground">
                    {formatDate(atual.data.dataInicio)} – {formatDate(atual.data.dataFim)} · valores
                    previstos
                  </span>
                )
              }
            >
              {atual.isError ? (
                <p className="px-5 pb-5 text-sm text-destructive">{errMsg(atual.error)}</p>
              ) : !atual.data ? (
                <div className="grid gap-2 px-5 pb-5">
                  {Array.from({ length: 4 }).map((_, i) => (
                    <Skeleton key={i} className="h-8" />
                  ))}
                </div>
              ) : (
                <dl className="divide-y border-t text-sm">
                  <Item rotulo="Mesada base" valor={formatBRL(atual.data.mesadaBase)} />
                  <Item
                    rotulo="Bônus de tarefas"
                    valor={`+ ${formatBRL(atual.data.somaBonus)}`}
                    tom="ok"
                  />
                  <Item
                    rotulo="Multas"
                    valor={`− ${formatBRL(atual.data.somaMultas)}`}
                    tom={atual.data.somaMultas > 0 ? "ruim" : undefined}
                  />
                  <Item
                    rotulo="Saldo devedor anterior"
                    valor={formatBRL(atual.data.saldoDevedorAnterior)}
                    tom={atual.data.saldoDevedorAnterior > 0 ? "ruim" : undefined}
                  />
                </dl>
              )}
            </Panel>

            <Panel title={`Resultado previsto${filho ? ` de ${filho.apelido || filho.nome}` : ""}`}>
              {atual.data ? (
                <div className="px-5 pb-5">
                  <div className="text-sm text-muted-foreground">Valor final a receber</div>
                  <div className="font-display text-3xl font-bold tabular-nums tracking-tight">
                    {formatBRL(atual.data.valorFinalPrevisto)}
                  </div>
                  <div className="mt-4 flex items-center justify-between gap-3 border-t pt-3 text-sm">
                    <span className="text-muted-foreground">Saldo devedor previsto</span>
                    {atual.data.saldoDevedorPrevisto > 0 ? (
                      <span className="font-medium tabular-nums text-destructive">
                        {formatBRL(atual.data.saldoDevedorPrevisto)}
                      </span>
                    ) : (
                      <StatusPill tone="ok">Sem dívida</StatusPill>
                    )}
                  </div>
                </div>
              ) : (
                <div className="px-5 pb-5">
                  <Skeleton className="h-9 w-40" />
                </div>
              )}
            </Panel>
          </div>

          <Panel
            title="Ciclos fechados"
            className="mt-6"
            aside={
              hist.data && hist.data.length > 0 ? (
                <span className="text-sm text-muted-foreground">
                  {hist.data.length} {hist.data.length === 1 ? "ciclo" : "ciclos"}
                </span>
              ) : undefined
            }
          >
            {hist.isError ? (
              <div className="px-5 pb-5">
                <ErrorAlert title="Não foi possível carregar o histórico" error={hist.error} />
              </div>
            ) : hist.isPending ? (
              <div className="grid gap-2 px-5 pb-5">
                {Array.from({ length: 3 }).map((_, i) => (
                  <Skeleton key={i} className="h-10" />
                ))}
              </div>
            ) : ciclosOrdenados.length === 0 ? (
              <div className="border-t px-6 py-10 text-center">
                <p className="font-medium">Nenhum ciclo fechado</p>
                <p className="mt-1 text-sm text-muted-foreground">
                  Quando você fechar um ciclo, ele aparecerá aqui.
                </p>
              </div>
            ) : (
              <>
                <ul className="divide-y border-t sm:hidden">
                  {ciclosOrdenados.map((c) => (
                    <li key={c.id} className="px-5 py-4">
                      <div className="flex items-baseline justify-between gap-3">
                        <span className="text-sm font-medium">
                          {formatDate(c.dataInicio)} – {formatDate(c.dataFim)}
                        </span>
                        <span className="font-semibold tabular-nums">
                          {formatBRL(c.valorFinal)}
                        </span>
                      </div>
                      <dl className="mt-2 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
                        <Item compacto rotulo="Mesada" valor={formatBRL(c.mesadaBase)} />
                        <Item
                          compacto
                          rotulo="Bônus"
                          valor={`+ ${formatBRL(c.somaBonus)}`}
                          tom="ok"
                        />
                        <Item
                          compacto
                          rotulo="Multas"
                          valor={`− ${formatBRL(c.somaMultas)}`}
                          tom={c.somaMultas > 0 ? "ruim" : undefined}
                        />
                        <Item
                          compacto
                          rotulo="Dívida"
                          valor={
                            c.saldoDevedorResultante > 0
                              ? formatBRL(c.saldoDevedorResultante)
                              : "Sem dívida"
                          }
                          tom={c.saldoDevedorResultante > 0 ? "ruim" : undefined}
                        />
                      </dl>
                    </li>
                  ))}
                </ul>
                <div className="hidden overflow-x-auto border-t sm:block">
                  <Table>
                    <TableHeader>
                      <TableRow>
                        <TableHead className="pl-5">Período</TableHead>
                        <TableHead className="text-right">Mesada</TableHead>
                        <TableHead className="text-right">Bônus</TableHead>
                        <TableHead className="text-right">Multas</TableHead>
                        <TableHead className="text-right">Dívida anterior</TableHead>
                        <TableHead className="text-right">Valor final</TableHead>
                        <TableHead className="pr-5 text-right">Dívida resultante</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {ciclosOrdenados.map((c) => (
                        <TableRow key={c.id}>
                          <TableCell className="whitespace-nowrap pl-5">
                            {formatDate(c.dataInicio)} – {formatDate(c.dataFim)}
                          </TableCell>
                          <TableCell className="text-right tabular-nums">
                            {formatBRL(c.mesadaBase)}
                          </TableCell>
                          <TableCell className="text-right tabular-nums text-success">
                            + {formatBRL(c.somaBonus)}
                          </TableCell>
                          <TableCell
                            className={cn(
                              "text-right tabular-nums",
                              c.somaMultas > 0 && "text-destructive",
                            )}
                          >
                            − {formatBRL(c.somaMultas)}
                          </TableCell>
                          <TableCell className="text-right tabular-nums">
                            {formatBRL(c.saldoDevedorAnterior)}
                          </TableCell>
                          <TableCell className="text-right font-semibold tabular-nums">
                            {formatBRL(c.valorFinal)}
                          </TableCell>
                          <TableCell
                            className={cn(
                              "pr-5 text-right tabular-nums",
                              c.saldoDevedorResultante > 0
                                ? "font-medium text-destructive"
                                : "text-muted-foreground",
                            )}
                          >
                            {c.saldoDevedorResultante > 0
                              ? formatBRL(c.saldoDevedorResultante)
                              : "Sem dívida"}
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </div>
              </>
            )}
          </Panel>
        </>
      )}

      {fechar && uid && atual.data && (
        <FecharDialog
          uid={uid}
          nome={filho?.nome ?? ""}
          inicio={atual.data.dataInicio.slice(0, 10)}
          fim={atual.data.dataFim.slice(0, 10)}
          previsto={atual.data.valorFinalPrevisto}
          onClose={() => setFechar(false)}
        />
      )}
    </>
  );
}

function Item({
  rotulo,
  valor,
  tom,
  compacto,
}: {
  rotulo: string;
  valor: string;
  tom?: "ok" | "ruim" | undefined;
  compacto?: boolean;
}) {
  return (
    <div className={cn("flex items-center justify-between gap-3", !compacto && "px-5 py-3")}>
      <dt className="text-muted-foreground">{rotulo}</dt>
      <dd
        className={cn(
          "font-medium tabular-nums",
          tom === "ok" && "text-success",
          tom === "ruim" && "text-destructive",
        )}
      >
        {valor}
      </dd>
    </div>
  );
}

function FecharDialog({
  uid,
  nome,
  inicio,
  fim,
  previsto,
  onClose,
}: {
  uid: string;
  nome: string;
  inicio: string;
  fim: string;
  previsto: number;
  onClose: () => void;
}) {
  const qc = useQueryClient();
  const [di, setDi] = useState(inicio);
  const [df, setDf] = useState(fim);
  const [err, setErr] = useState<string | null>(null);
  const m = useMutation({
    mutationFn: () => {
      if (!di || !df) throw new Error("Informe as duas datas.");
      if (df < di) throw new Error("A data final deve ser posterior à inicial.");
      return fecharCiclo({ usuarioComumId: uid, dataInicio: di, dataFim: df });
    },
    onSuccess: (c) => {
      toast.success(`Ciclo fechado: ${formatBRL(c.valorFinal)}.`);
      qc.invalidateQueries({ queryKey: ["ciclo-hist", uid] });
      qc.invalidateQueries({ queryKey: ["ciclo-atual", uid] });
      qc.invalidateQueries({ queryKey: ["filhos"] });
      onClose();
    },
    onError: (e) => setErr(errMsg(e)),
  });
  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Fechar ciclo — {nome}</DialogTitle>
          <DialogDescription>
            Confira o período. O fechamento é definitivo e não pode ser desfeito.
          </DialogDescription>
        </DialogHeader>
        <p className="rounded-lg border bg-muted/40 px-3 py-2 text-sm">
          Valor previsto para este período:{" "}
          <strong className="tabular-nums">{formatBRL(previsto)}</strong>
        </p>
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Data de início" htmlFor="di">
            <Input id="di" type="date" value={di} onChange={(e) => setDi(e.target.value)} />
          </Field>
          <Field label="Data de fim" htmlFor="df">
            <Input id="df" type="date" value={df} onChange={(e) => setDf(e.target.value)} />
          </Field>
        </div>
        {err && <p className="text-sm font-medium text-destructive">{err}</p>}
        <DialogFooter>
          <Button variant="outline" onClick={onClose}>
            Cancelar
          </Button>
          <Button
            disabled={m.isPending}
            onClick={() => {
              setErr(null);
              m.mutate();
            }}
          >
            {m.isPending ? "Fechando…" : "Fechar ciclo"}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
