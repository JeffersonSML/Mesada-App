import { Check, X } from "lucide-react";
import { StatusPill } from "@/components/app/kit";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { formatBRL, formatDate, type ExecucaoPendente } from "@/lib/api";

export const STATUS_EXECUCAO: Record<
  ExecucaoPendente["status"],
  { label: string; tone: "ok" | "warn" | "danger" }
> = {
  Feito: { label: "Feito", tone: "ok" },
  Parcial: { label: "Parcial", tone: "warn" },
  NaoFeito: { label: "Não feito", tone: "danger" },
};

/** Uma execução aguardando decisão. A API ainda não informa filho nem tarefa, então a linha mostra só o que existe. */
export function LinhaAprovacao({
  e,
  busy,
  onDecidir,
  selecao,
}: {
  e: ExecucaoPendente;
  busy: boolean;
  onDecidir: (id: string, ok: boolean) => void;
  selecao?: { marcada: boolean; alternar: () => void };
}) {
  const s = STATUS_EXECUCAO[e.status];
  const data = formatDate(e.dataExecucao);
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-3 px-5 py-3.5">
      {selecao && (
        <span className="-m-3 grid size-11 place-items-center">
          <Checkbox
            checked={selecao.marcada}
            onCheckedChange={selecao.alternar}
            aria-label={`Selecionar execução de ${data}`}
            disabled={busy}
            className="size-5"
          />
        </span>
      )}
      <div className="min-w-0 flex-1 basis-48">
        <div className="flex flex-wrap items-center gap-2">
          <StatusPill tone={s.tone}>{s.label}</StatusPill>
          {e.status === "Parcial" && e.percentualConclusao != null && (
            <span className="text-xs text-muted-foreground">
              {e.percentualConclusao}% concluído
            </span>
          )}
        </div>
        <div className="mt-1 text-sm text-muted-foreground">Executada em {data}</div>
      </div>
      <div className="text-right tabular-nums">
        {e.valorCalculado != null && (
          <div className="font-semibold">{formatBRL(e.valorCalculado)}</div>
        )}
        {e.pontosCalculado != null && (
          <div className="text-xs text-muted-foreground">{e.pontosCalculado} pontos</div>
        )}
      </div>
      <div className="flex gap-2">
        <Button
          variant="outline"
          size="sm"
          disabled={busy}
          aria-label={`Rejeitar execução de ${data}`}
          onClick={() => onDecidir(e.id, false)}
        >
          <X className="size-4" /> Rejeitar
        </Button>
        <Button
          size="sm"
          disabled={busy}
          aria-label={`Aprovar execução de ${data}`}
          onClick={() => onDecidir(e.id, true)}
        >
          <Check className="size-4" /> Aprovar
        </Button>
      </div>
    </li>
  );
}
