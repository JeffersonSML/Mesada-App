import { createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { toast } from "sonner";
import { Check, ClipboardCheck, RefreshCw, X } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ConfirmDialog, EmptyState, ErrorAlert } from "@/components/app/common";
import { LinhaAprovacao, STATUS_EXECUCAO } from "@/components/app/LinhaAprovacao";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Skeleton } from "@/components/ui/skeleton";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  aprovarExecucao,
  errMsg,
  formatBRL,
  formatDate,
  listarPendentes,
  rejeitarExecucao,
  type ExecucaoPendente,
} from "@/lib/api";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/_app/aprovacoes")({
  head: () => ({
    meta: [
      { title: "Aprovações Pendentes — MesadApp" },
      {
        name: "description",
        content: "Aprove ou rejeite as tarefas concluídas pelos seus filhos.",
      },
      { property: "og:title", content: "Aprovações Pendentes — MesadApp" },
      {
        property: "og:description",
        content: "Aprove ou rejeite as tarefas concluídas pelos seus filhos.",
      },
    ],
  }),
  component: AprovacoesPage,
});

type Filtro = "todas" | ExecucaoPendente["status"];
const FILTROS: Filtro[] = ["todas", "Feito", "Parcial", "NaoFeito"];

const dia = (iso: string) => iso.slice(0, 10);

function rotuloDoDia(iso: string) {
  const hoje = new Date();
  const ontem = new Date(hoje);
  ontem.setDate(hoje.getDate() - 1);
  const fmt = (d: Date) =>
    `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  if (dia(iso) === fmt(hoje)) return "Hoje";
  if (dia(iso) === fmt(ontem)) return "Ontem";
  return formatDate(dia(iso));
}

function AprovacoesPage() {
  const qc = useQueryClient();
  const { data, isPending, isError, error, refetch, isFetching } = useQuery({
    queryKey: ["pendentes"],
    queryFn: listarPendentes,
  });
  const [filtro, setFiltro] = useState<Filtro>("todas");
  const [marcadas, setMarcadas] = useState<Set<string>>(new Set());
  const [lote, setLote] = useState<boolean>(true);
  const [loteAberto, setLoteAberto] = useState(false);
  const [qtdLote, setQtdLote] = useState(0);
  const abrirLote = (ok: boolean, qtd: number) => {
    setQtdLote(qtd);
    setLote(ok);
    setLoteAberto(true);
  };

  const refrescar = () => {
    qc.invalidateQueries({ queryKey: ["pendentes"] });
    qc.invalidateQueries({ queryKey: ["ciclo-atual"] });
  };

  const decidir = useMutation({
    mutationFn: ({ id, ok }: { id: string; ok: boolean }) =>
      ok ? aprovarExecucao(id) : rejeitarExecucao(id),
    onSuccess: (_, v) => {
      toast.success(v.ok ? "Execução aprovada." : "Execução rejeitada.");
      setMarcadas((m) => {
        const n = new Set(m);
        n.delete(v.id);
        return n;
      });
      refrescar();
    },
    onError: (e) => toast.error(errMsg(e)),
  });

  const emLote = useMutation({
    mutationFn: async ({ ids, ok }: { ids: string[]; ok: boolean }) => {
      const r = await Promise.allSettled(
        ids.map((id) => (ok ? aprovarExecucao(id) : rejeitarExecucao(id))),
      );
      return { ok, feitas: r.filter((x) => x.status === "fulfilled").length, total: ids.length };
    },
    onSuccess: ({ ok, feitas, total }) => {
      const verbo = ok ? "aprovadas" : "rejeitadas";
      if (feitas === total) toast.success(`${feitas} execuções ${verbo}.`);
      else toast.warning(`${feitas} de ${total} execuções ${verbo}. As demais continuam na fila.`);
      setMarcadas(new Set());
      setLoteAberto(false);
      refrescar();
    },
    onError: (e) => {
      toast.error(errMsg(e));
      setLoteAberto(false);
    },
  });

  const todas = data ?? [];
  const contagem = (f: Filtro) =>
    f === "todas" ? todas.length : todas.filter((e) => e.status === f).length;
  const visiveis = useMemo(() => {
    const l = filtro === "todas" ? todas : todas.filter((e) => e.status === filtro);
    return [...l].sort((a, b) => b.dataExecucao.localeCompare(a.dataExecucao));
  }, [todas, filtro]);
  const grupos = useMemo(() => {
    const m = new Map<string, ExecucaoPendente[]>();
    for (const e of visiveis)
      m.set(dia(e.dataExecucao), [...(m.get(dia(e.dataExecucao)) ?? []), e]);
    return [...m.entries()];
  }, [visiveis]);

  const idsVisiveis = visiveis.map((e) => e.id);
  const marcadasVisiveis = idsVisiveis.filter((id) => marcadas.has(id));
  const todasMarcadas = idsVisiveis.length > 0 && marcadasVisiveis.length === idsVisiveis.length;
  const alternar = (id: string) =>
    setMarcadas((m) => {
      const n = new Set(m);
      if (n.has(id)) n.delete(id);
      else n.add(id);
      return n;
    });
  const total = visiveis.reduce((s, e) => s + (e.valorCalculado ?? 0), 0);
  const busyId = decidir.isPending ? (decidir.variables?.id ?? null) : null;
  const ocupado = emLote.isPending || decidir.isPending;

  return (
    <>
      <PageHeader
        title="Aprovações Pendentes"
        description="Tarefas que seus filhos registraram e aguardam sua confirmação."
        actions={
          <Button variant="outline" onClick={() => refetch()} disabled={isFetching}>
            <RefreshCw className={cn("size-4", isFetching && "animate-spin")} /> Atualizar
          </Button>
        }
      />
      {isError && <ErrorAlert title="Não foi possível carregar as aprovações" error={error} />}

      {isPending ? (
        <div className="grid gap-3">
          {Array.from({ length: 4 }).map((_, i) => (
            <Skeleton key={i} className="h-16 rounded-xl" />
          ))}
        </div>
      ) : todas.length === 0 ? (
        <EmptyState
          icon={ClipboardCheck}
          title="Tudo em dia"
          text="Não há execuções aguardando aprovação."
        />
      ) : (
        <>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <Tabs value={filtro} onValueChange={(v) => setFiltro(v as Filtro)}>
              <TabsList>
                {FILTROS.map((f) => (
                  <TabsTrigger key={f} value={f} disabled={f !== "todas" && contagem(f) === 0}>
                    {f === "todas" ? "Todas" : STATUS_EXECUCAO[f].label}
                    <span className="ml-1.5 tabular-nums text-muted-foreground">{contagem(f)}</span>
                  </TabsTrigger>
                ))}
              </TabsList>
            </Tabs>
            <p className="text-sm text-muted-foreground">
              <span className="font-semibold tabular-nums text-foreground">{visiveis.length}</span>{" "}
              {visiveis.length === 1 ? "execução" : "execuções"} · {formatBRL(total)}
            </p>
          </div>

          <section className="overflow-hidden rounded-xl border bg-card shadow-soft">
            <div className="flex flex-wrap items-center gap-3 border-b bg-muted/40 px-5 py-2.5">
              <Checkbox
                checked={todasMarcadas}
                onCheckedChange={(c) => setMarcadas(c ? new Set(idsVisiveis) : new Set())}
                aria-label="Selecionar todas as execuções visíveis"
                disabled={ocupado}
              />
              {marcadasVisiveis.length === 0 ? (
                <span className="text-sm text-muted-foreground">
                  Selecione várias para decidir de uma vez.
                </span>
              ) : (
                <>
                  <span className="text-sm font-medium tabular-nums">
                    {marcadasVisiveis.length} selecionadas
                  </span>
                  <div className="ml-auto flex gap-2">
                    <Button
                      variant="outline"
                      size="sm"
                      disabled={ocupado}
                      onClick={() => abrirLote(false, marcadasVisiveis.length)}
                    >
                      <X className="size-4" /> Rejeitar
                    </Button>
                    <Button
                      size="sm"
                      disabled={ocupado}
                      onClick={() => abrirLote(true, marcadasVisiveis.length)}
                    >
                      <Check className="size-4" /> Aprovar selecionadas
                    </Button>
                  </div>
                </>
              )}
            </div>

            {grupos.map(([d, itens]) => (
              <div key={d}>
                <h2 className="border-b bg-muted/20 px-5 py-1.5 text-xs font-medium text-muted-foreground">
                  {rotuloDoDia(d)}
                </h2>
                <ul className="divide-y border-b last:border-b-0">
                  {itens.map((e) => (
                    <LinhaAprovacao
                      key={e.id}
                      e={e}
                      busy={busyId === e.id || emLote.isPending}
                      onDecidir={(id, ok) => decidir.mutate({ id, ok })}
                      selecao={{ marcada: marcadas.has(e.id), alternar: () => alternar(e.id) }}
                    />
                  ))}
                </ul>
              </div>
            ))}
          </section>
        </>
      )}

      <ConfirmDialog
        open={loteAberto}
        onOpenChange={setLoteAberto}
        title={lote ? "Aprovar as execuções selecionadas?" : "Rejeitar as execuções selecionadas?"}
        description={`${qtdLote} ${qtdLote === 1 ? "execução será" : "execuções serão"} ${lote ? "aprovadas e entram no cálculo da mesada" : "rejeitadas e não entram no cálculo da mesada"}.`}
        confirmLabel={lote ? "Aprovar" : "Rejeitar"}
        destructive={lote === false}
        pending={emLote.isPending}
        onConfirm={() => emLote.mutate({ ids: marcadasVisiveis, ok: lote })}
      />
    </>
  );
}
