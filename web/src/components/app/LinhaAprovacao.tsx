import { useQuery } from "@tanstack/react-query";
import { Camera, Check, X } from "lucide-react";
import { useState } from "react";
import { ChildAvatar, StatusPill } from "@/components/app/kit";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Skeleton } from "@/components/ui/skeleton";
import { formatBRL, formatDate, listarEvidencias, type ExecucaoPendente } from "@/lib/api";

export const STATUS_EXECUCAO: Record<
  ExecucaoPendente["status"],
  { label: string; tone: "ok" | "warn" | "danger" }
> = {
  Feito: { label: "Feito", tone: "ok" },
  Parcial: { label: "Parcial", tone: "warn" },
  NaoFeito: { label: "Não feito", tone: "danger" },
};

/** Uma execução aguardando decisão: tarefa e filho vêm da API (nomeTarefa/nomeFilho). */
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
  const tarefa = e.nomeTarefa || "Tarefa sem nome";
  const [fotos, setFotos] = useState(false);
  const pedeFoto = e.tipoEvidencia === "Foto";
  const quem = `${tarefa}${e.nomeFilho ? ` de ${e.nomeFilho}` : ""}`;
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-3 px-5 py-3.5">
      {selecao && (
        <span className="-m-3 grid size-11 place-items-center">
          <Checkbox
            checked={selecao.marcada}
            onCheckedChange={selecao.alternar}
            aria-label={`Selecionar ${quem}, ${data}`}
            disabled={busy}
            className="size-5"
          />
        </span>
      )}
      <div className="min-w-0 flex-1 basis-48">
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-medium">{tarefa}</span>
          <StatusPill tone={s.tone}>{s.label}</StatusPill>
          {e.status === "Parcial" && e.percentualConclusao != null && (
            <span className="text-xs text-muted-foreground">
              {e.percentualConclusao}% concluído
            </span>
          )}
        </div>
        <div className="mt-1 flex items-center gap-2 text-sm text-muted-foreground">
          {e.nomeFilho && <ChildAvatar name={e.nomeFilho} className="size-5 text-[10px]" />}
          <span>
            {e.nomeFilho ? `${e.nomeFilho} · ` : ""}executada em {data}
          </span>
        </div>
        {pedeFoto &&
          (e.quantidadeEvidencias > 0 ? (
            <Button
              variant="link"
              size="sm"
              className="mt-1 h-auto p-0 text-sm"
              onClick={() => setFotos(true)}
              aria-label={`Ver ${e.quantidadeEvidencias} ${e.quantidadeEvidencias === 1 ? "foto" : "fotos"} de ${quem}`}
            >
              <Camera className="size-4" />
              Ver {e.quantidadeEvidencias === 1 ? "foto" : `${e.quantidadeEvidencias} fotos`}
            </Button>
          ) : (
            <p className="mt-1 text-sm text-muted-foreground">
              Esta tarefa pede foto e nenhuma foi enviada.
            </p>
          ))}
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
          aria-label={`Rejeitar ${quem}, ${data}`}
          onClick={() => onDecidir(e.id, false)}
        >
          <X className="size-4" /> Rejeitar
        </Button>
        <Button
          size="sm"
          disabled={busy}
          aria-label={`Aprovar ${quem}, ${data}`}
          onClick={() => onDecidir(e.id, true)}
        >
          <Check className="size-4" /> Aprovar
        </Button>
      </div>
      {fotos && <FotosDialog execucaoId={e.id} titulo={quem} onClose={() => setFotos(false)} />}
    </li>
  );
}

function FotosDialog({
  execucaoId,
  titulo,
  onClose,
}: {
  execucaoId: string;
  titulo: string;
  onClose: () => void;
}) {
  // Links expiram em 10 min: não reaproveitar do cache por mais que isso.
  const q = useQuery({
    queryKey: ["evidencias", execucaoId],
    queryFn: () => listarEvidencias(execucaoId),
    gcTime: 0,
    staleTime: 0,
  });
  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-w-xl">
        <DialogHeader>
          <DialogTitle>Foto enviada</DialogTitle>
          <DialogDescription>{titulo}</DialogDescription>
        </DialogHeader>
        {q.isPending && <Skeleton className="h-64 w-full rounded-lg" />}
        {q.isError && (
          <p className="text-sm text-destructive">
            Não foi possível carregar a foto agora. Feche e tente de novo.
          </p>
        )}
        {q.data && (
          <div className="grid gap-3">
            {q.data.map((f, i) => (
              <img
                key={f.id}
                src={f.url}
                alt={`Foto ${i + 1} de ${q.data.length} enviada para ${titulo}`}
                className="max-h-[60vh] w-full rounded-lg border object-contain"
              />
            ))}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
