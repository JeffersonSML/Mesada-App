import { Link, createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toast } from "sonner";
import { LifeBuoy, Search } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { EmptyState } from "@/components/app/common";
import { Panel, StatusPill } from "@/components/app/kit";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { ErroPainel, PRIORIDADE, TICKET, dataHora, haQuanto } from "@/components/admin/painel";
import {
  atualizarTicket,
  ticketsAdmin,
  type StatusTicket,
  type TicketAdminItem,
} from "@/lib/admin-api";
import { errMsg } from "@/lib/api";

export const Route = createFileRoute("/admin/_painel/suporte")({
  head: () => ({
    meta: [
      { title: "Suporte — Administração MesadApp" },
      { name: "description", content: "Fila de tickets abertos pelas famílias." },
      { name: "robots", content: "noindex" },
    ],
  }),
  component: SuportePage,
});

const PESO: Record<string, number> = { urgente: 0, alta: 1, normal: 2, baixa: 3 };
const encerrado = (s: StatusTicket) => s === "Resolvido" || s === "Fechado";

function SuportePage() {
  const [busca, setBusca] = useState("");
  const q = useQuery({ queryKey: ["admin", "tickets"], queryFn: ticketsAdmin });

  const termo = busca.trim().toLowerCase();
  const filtrados = (q.data ?? []).filter(
    (t) =>
      !termo ||
      t.assunto.toLowerCase().includes(termo) ||
      t.nomeFamilia.toLowerCase().includes(termo),
  );
  const abertos = filtrados
    .filter((t) => !encerrado(t.status))
    .sort(
      (a, b) =>
        (PESO[a.prioridade] ?? 9) - (PESO[b.prioridade] ?? 9) ||
        a.criadoEm.localeCompare(b.criadoEm),
    );
  const resolvidos = filtrados.filter((t) => encerrado(t.status));

  return (
    <div>
      <PageHeader
        title="Suporte"
        description="Pedidos de ajuda das famílias. Urgentes primeiro; dentro da mesma prioridade, os mais antigos."
      />
      <div className="relative mb-4 w-full sm:max-w-sm">
        <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
        <Input
          value={busca}
          onChange={(e) => setBusca(e.target.value)}
          placeholder="Buscar por assunto ou família"
          aria-label="Buscar ticket por assunto ou família"
          className="pl-9"
        />
      </div>

      {q.isPending && <Skeleton className="h-56 w-full rounded-xl" />}
      {q.isError && <ErroPainel title="Não foi possível carregar os tickets" error={q.error} />}
      {q.data &&
        (q.data.length === 0 ? (
          <EmptyState
            icon={LifeBuoy}
            title="Nenhum ticket"
            text="Quando um responsável pedir ajuda pelo app, o ticket aparece aqui."
          />
        ) : filtrados.length === 0 ? (
          <EmptyState icon={Search} title="Nada encontrado" text="Mude o termo da busca." />
        ) : (
          <div className="grid gap-5">
            <Grupo titulo="Em aberto" itens={abertos} vazio="Nenhum ticket em aberto." />
            <Grupo titulo="Resolvidos" itens={resolvidos} vazio="Nenhum ticket resolvido ainda." />
          </div>
        ))}
    </div>
  );
}

function Grupo({
  titulo,
  itens,
  vazio,
}: {
  titulo: string;
  itens: TicketAdminItem[];
  vazio: string;
}) {
  return (
    <Panel
      title={titulo}
      aside={<span className="text-sm text-muted-foreground tabular-nums">{itens.length}</span>}
    >
      {itens.length === 0 ? (
        <p className="border-t px-5 py-4 text-sm text-muted-foreground">{vazio}</p>
      ) : (
        <ul className="divide-y border-t">
          {itens.map((t) => (
            <Linha key={t.id} t={t} />
          ))}
        </ul>
      )}
    </Panel>
  );
}

function Linha({ t }: { t: TicketAdminItem }) {
  const qc = useQueryClient();
  const m = useMutation({
    mutationFn: (status: StatusTicket) => atualizarTicket(t.id, status),
    onSuccess: () => {
      toast.success("Situação do ticket atualizada.");
      qc.invalidateQueries({ queryKey: ["admin", "tickets"] });
      qc.invalidateQueries({ queryKey: ["admin", "metricas"] });
      qc.invalidateQueries({ queryKey: ["admin", "familia", t.familiaId] });
    },
    onError: (e) => toast.error(errMsg(e)),
  });
  const p = PRIORIDADE[t.prioridade] ?? { rotulo: t.prioridade, tom: "neutral" as const };
  return (
    <li className="flex flex-col gap-3 px-5 py-4 sm:flex-row sm:items-start sm:justify-between">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-medium">{t.assunto}</span>
          <StatusPill tone={p.tom}>{p.rotulo}</StatusPill>
        </div>
        <p className="mt-0.5 text-sm text-muted-foreground">
          <Link
            to="/admin/familias/$id"
            params={{ id: t.familiaId }}
            className="hover:underline focus-visible:underline"
          >
            {t.nomeFamilia}
          </Link>
          {t.nomeMaster ? ` · ${t.nomeMaster}` : ""} ·{" "}
          <time dateTime={t.criadoEm} title={dataHora(t.criadoEm)}>
            {haQuanto(t.criadoEm)}
          </time>
        </p>
        {t.descricao && (
          <details className="mt-2 text-sm">
            <summary className="cursor-pointer text-muted-foreground hover:text-foreground">
              Ver descrição
            </summary>
            <p className="mt-1.5 max-w-2xl whitespace-pre-wrap">{t.descricao}</p>
          </details>
        )}
      </div>
      <Select
        value={t.status}
        onValueChange={(v) => m.mutate(v as StatusTicket)}
        disabled={m.isPending}
      >
        <SelectTrigger className="w-full sm:w-44" aria-label={`Situação do ticket: ${t.assunto}`}>
          <SelectValue />
        </SelectTrigger>
        <SelectContent>
          {(Object.keys(TICKET) as StatusTicket[]).map((s) => (
            <SelectItem key={s} value={s}>
              {TICKET[s]}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </li>
  );
}
