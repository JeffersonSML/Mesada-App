import { Link, createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toast } from "sonner";
import { ArrowLeft, Ban, RotateCcw } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ConfirmDialog } from "@/components/app/common";
import { ChildAvatar, Panel, StatusPill } from "@/components/app/kit";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import {
  ASSINATURA,
  COBRANCA,
  ErroPainel,
  FAMILIA,
  Pilula,
  PRIORIDADE,
  TICKET,
  dataHora,
  haQuanto,
} from "@/components/admin/painel";
import {
  familiaAdmin,
  reativarFamilia,
  suspenderFamilia,
  type FamiliaAdminDetalhe,
} from "@/lib/admin-api";
import { errMsg, formatBRL, formatDate } from "@/lib/api";

export const Route = createFileRoute("/admin/_painel/familias/$id")({
  head: () => ({
    meta: [
      { title: "Família — Administração MesadApp" },
      {
        name: "description",
        content: "Responsáveis, filhos, plano, cobranças e tickets de uma família.",
      },
      { name: "robots", content: "noindex" },
    ],
  }),
  component: FamiliaPage,
});

function FamiliaPage() {
  const { id } = Route.useParams();
  const q = useQuery({ queryKey: ["admin", "familia", id], queryFn: () => familiaAdmin(id) });
  return (
    <div>
      <Link
        to="/admin/familias"
        className="mb-3 inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground"
      >
        <ArrowLeft className="size-4" /> Todas as famílias
      </Link>
      {q.isPending && <Skeleton className="h-64 w-full rounded-xl" />}
      {q.isError && <ErroPainel title="Não foi possível carregar a família" error={q.error} />}
      {q.data && <Detalhe d={q.data} />}
    </div>
  );
}

function Detalhe({ d }: { d: FamiliaAdminDetalhe }) {
  const qc = useQueryClient();
  const f = d.familia;
  const [confirmar, setConfirmar] = useState(false);
  const suspensa = f.status === "Suspensa";

  const alterar = useMutation({
    mutationFn: () => (suspensa ? reativarFamilia(f.id) : suspenderFamilia(f.id)),
    onSuccess: () => {
      toast.success(suspensa ? "Família reativada." : "Família suspensa.");
      setConfirmar(false);
      qc.invalidateQueries({ queryKey: ["admin", "familia", f.id] });
      qc.invalidateQueries({ queryKey: ["admin", "familias"] });
      qc.invalidateQueries({ queryKey: ["admin", "metricas"] });
    },
    onError: (e) => {
      setConfirmar(false);
      toast.error(errMsg(e));
    },
  });

  return (
    <>
      <PageHeader
        title={f.nome}
        actions={
          f.status === "Excluida" ? undefined : suspensa ? (
            <Button variant="outline" onClick={() => setConfirmar(true)}>
              <RotateCcw className="size-4" /> Reativar família
            </Button>
          ) : (
            <Button
              variant="outline"
              className="text-destructive hover:text-destructive"
              onClick={() => setConfirmar(true)}
            >
              <Ban className="size-4" /> Suspender família
            </Button>
          )
        }
      />
      <p className="-mt-3 mb-5">
        <Pilula mapa={FAMILIA} valor={f.status} />
      </p>

      <div className="grid items-start gap-5 lg:grid-cols-2">
        <Panel
          title="Responsáveis"
          aside={
            <span className="text-sm text-muted-foreground tabular-nums">{d.masters.length}</span>
          }
        >
          <ul className="divide-y border-t">
            {d.masters.map((m) => (
              <li key={m.id} className="flex items-center gap-3 px-5 py-3">
                <ChildAvatar name={m.nome} />
                <div className="min-w-0 flex-1">
                  <div className="truncate font-medium">{m.nome}</div>
                  <div className="truncate text-sm text-muted-foreground">{m.email}</div>
                </div>
                {m.isFinanceiro && <StatusPill tone="info">Financeiro</StatusPill>}
              </li>
            ))}
          </ul>
        </Panel>

        <Panel
          title="Filhos"
          aside={
            <span className="text-sm text-muted-foreground tabular-nums">{d.filhos.length}</span>
          }
        >
          {d.filhos.length === 0 ? (
            <p className="border-t px-5 py-4 text-sm text-muted-foreground">
              Nenhum filho cadastrado.
            </p>
          ) : (
            <ul className="divide-y border-t">
              {d.filhos.map((c) => (
                <li key={c.id} className="flex items-center gap-3 px-5 py-3">
                  <ChildAvatar name={c.nome} />
                  <div className="min-w-0 flex-1 truncate font-medium">
                    {c.apelido ? `${c.nome} (${c.apelido})` : c.nome}
                  </div>
                  <span className="text-sm tabular-nums text-muted-foreground">
                    {formatBRL(c.mesadaBase)}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Panel>

        <Panel title="Assinatura e cobranças">
          <div className="border-t px-5 py-4">
            {f.assinatura ? (
              <p className="flex flex-wrap items-center gap-2">
                <span className="font-medium">{f.assinatura.planoNome}</span>
                <span className="text-muted-foreground tabular-nums">
                  {f.assinatura.precoMensal > 0
                    ? `${formatBRL(f.assinatura.precoMensal)}/mês`
                    : "grátis"}
                </span>
                <Pilula mapa={ASSINATURA} valor={f.assinatura.status} />
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">Esta família não tem assinatura.</p>
            )}
          </div>
          {d.cobrancas.length > 0 && (
            <ul className="divide-y border-t">
              {d.cobrancas.map((c) => (
                <li
                  key={c.id}
                  className="flex items-center justify-between gap-3 px-5 py-2.5 text-sm"
                >
                  <span className="tabular-nums text-muted-foreground">
                    {formatDate(c.dataCobranca)}
                  </span>
                  <span className="flex items-center gap-3">
                    <span className="tabular-nums">{formatBRL(c.valor)}</span>
                    <Pilula mapa={COBRANCA} valor={c.status} />
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Panel>

        <Panel
          title="Tickets de suporte"
          aside={
            <span className="text-sm text-muted-foreground tabular-nums">{d.tickets.length}</span>
          }
        >
          {d.tickets.length === 0 ? (
            <p className="border-t px-5 py-4 text-sm text-muted-foreground">
              Esta família não abriu tickets.
            </p>
          ) : (
            <ul className="divide-y border-t">
              {d.tickets.map((t) => (
                <li key={t.id} className="px-5 py-3">
                  <div className="flex items-start justify-between gap-3">
                    <span className="font-medium">{t.assunto}</span>
                    <StatusPill tone={PRIORIDADE[t.prioridade]?.tom ?? "neutral"}>
                      {PRIORIDADE[t.prioridade]?.rotulo ?? t.prioridade}
                    </StatusPill>
                  </div>
                  <div className="mt-0.5 text-sm text-muted-foreground">
                    {TICKET[t.status]} ·{" "}
                    <time dateTime={t.criadoEm} title={dataHora(t.criadoEm)}>
                      {haQuanto(t.criadoEm)}
                    </time>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Panel>
      </div>

      <ConfirmDialog
        open={confirmar}
        onOpenChange={setConfirmar}
        title={suspensa ? `Reativar ${f.nome}?` : `Suspender ${f.nome}?`}
        description={
          suspensa
            ? "Os responsáveis e os filhos voltam a conseguir entrar e usar o app."
            : "Responsáveis e filhos perdem o acesso em até 30 segundos, inclusive quem já está logado, e não conseguem entrar de novo. Os dados são mantidos. Você pode reativar a qualquer momento."
        }
        confirmLabel={suspensa ? "Reativar" : "Suspender"}
        destructive={!suspensa}
        pending={alterar.isPending}
        onConfirm={() => alterar.mutate()}
      />
    </>
  );
}
