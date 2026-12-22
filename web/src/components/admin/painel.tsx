import { Lock } from "lucide-react";
import { ApiError } from "@/lib/api";
import { ErrorAlert } from "@/components/app/common";
import { StatusPill } from "@/components/app/kit";
import type {
  StatusAssinatura,
  StatusCobranca,
  StatusFamilia,
  StatusTicket,
} from "@/lib/admin-api";

type Tom = "neutral" | "info" | "ok" | "warn" | "danger";

export const FAMILIA: Record<StatusFamilia, { rotulo: string; tom: Tom }> = {
  Ativa: { rotulo: "Ativa", tom: "ok" },
  Suspensa: { rotulo: "Suspensa", tom: "danger" },
  Excluida: { rotulo: "Excluída", tom: "neutral" },
};

export const ASSINATURA: Record<StatusAssinatura, { rotulo: string; tom: Tom }> = {
  Ativa: { rotulo: "Ativa", tom: "ok" },
  Trial: { rotulo: "Em teste", tom: "info" },
  Inadimplente: { rotulo: "Inadimplente", tom: "warn" },
  Cancelada: { rotulo: "Cancelada", tom: "neutral" },
};

export const COBRANCA: Record<StatusCobranca, { rotulo: string; tom: Tom }> = {
  Pago: { rotulo: "Pago", tom: "ok" },
  Pendente: { rotulo: "Pendente", tom: "warn" },
  Falhou: { rotulo: "Falhou", tom: "danger" },
  Estornado: { rotulo: "Estornado", tom: "neutral" },
};

export const TICKET: Record<StatusTicket, string> = {
  Aberto: "Aberto",
  EmAndamento: "Em andamento",
  Resolvido: "Resolvido",
  Fechado: "Fechado",
};

export const PRIORIDADE: Record<string, { rotulo: string; tom: Tom }> = {
  urgente: { rotulo: "Urgente", tom: "danger" },
  alta: { rotulo: "Alta", tom: "warn" },
  normal: { rotulo: "Normal", tom: "neutral" },
  baixa: { rotulo: "Baixa", tom: "neutral" },
};

export function Pilula<T extends string>({
  mapa,
  valor,
}: {
  mapa: Record<T, { rotulo: string; tom: Tom }>;
  valor: T;
}) {
  const m = mapa[valor] ?? { rotulo: String(valor), tom: "neutral" as Tom };
  return <StatusPill tone={m.tom}>{m.rotulo}</StatusPill>;
}

/** "há 3 dias", com a data completa no title de quem usa. */
export function haQuanto(iso: string, agora = Date.now()): string {
  const min = Math.max(0, Math.round((agora - new Date(iso).getTime()) / 60000));
  if (min < 1) return "agora";
  if (min < 60) return `há ${min} min`;
  const h = Math.round(min / 60);
  if (h < 24) return `há ${h} h`;
  const d = Math.round(h / 24);
  if (d < 60) return `há ${d} ${d === 1 ? "dia" : "dias"}`;
  return `há ${Math.round(d / 30)} meses`;
}

export const dataHora = (iso: string) =>
  new Date(iso).toLocaleString("pt-BR", { dateStyle: "short", timeStyle: "short" });

/** Erro de uma consulta do painel; 403 vira orientação em vez de falha genérica. */
export function ErroPainel({ title, error }: { title: string; error: unknown }) {
  if (error instanceof ApiError && error.status === 403) {
    return (
      <div className="flex items-start gap-3 rounded-xl border bg-card p-5">
        <Lock className="mt-0.5 size-5 shrink-0 text-muted-foreground" />
        <div>
          <p className="font-semibold">Seu grupo não tem acesso a esta área.</p>
          <p className="mt-1 text-sm text-muted-foreground">
            Peça a um Owner para liberar a permissão no grupo, em Grupos.
          </p>
        </div>
      </div>
    );
  }
  return <ErrorAlert title={title} error={error} />;
}
