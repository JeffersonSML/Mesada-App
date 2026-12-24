import { createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { toast } from "sonner";
import { Check, Loader2, Lock } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ConfirmDialog, ErrorAlert, Field } from "@/components/app/common";
import { Panel, StatusPill } from "@/components/app/kit";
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
  PAGARME_PUBLIC_KEY,
  cancelarAssinatura,
  contratarPlano,
  errMsg,
  formatBRL,
  formatDate,
  obterAssinatura,
  tokenizarCartao,
  type CobrancaInfo,
  type MinhaAssinatura,
  type PlanoInfo,
} from "@/lib/api";

export const Route = createFileRoute("/_app/assinatura")({
  head: () => ({
    meta: [
      { title: "Assinatura — MesadApp" },
      {
        name: "description",
        content: "Veja seu plano atual, contrate um plano pago e acompanhe as cobranças.",
      },
      { property: "og:title", content: "Assinatura — MesadApp" },
      {
        property: "og:description",
        content: "Veja seu plano atual, contrate um plano pago e acompanhe as cobranças.",
      },
    ],
  }),
  component: AssinaturaPage,
});

const STATUS: Record<
  NonNullable<MinhaAssinatura["status"]>,
  { texto: string; tom: "ok" | "warn" | "danger" | "neutral" }
> = {
  Ativa: { texto: "Em dia", tom: "ok" },
  Trial: { texto: "Aguardando pagamento", tom: "warn" },
  Inadimplente: { texto: "Pagamento pendente", tom: "danger" },
  Cancelada: { texto: "Cancelada", tom: "neutral" },
};

const COBRANCA: Record<
  CobrancaInfo["status"],
  { texto: string; tom: "ok" | "warn" | "danger" | "neutral" }
> = {
  Pago: { texto: "Pago", tom: "ok" },
  Pendente: { texto: "Pendente", tom: "warn" },
  Falhou: { texto: "Recusada", tom: "danger" },
  Estornado: { texto: "Estornada", tom: "neutral" },
};

function limite(n: number | null, singular: string, plural: string) {
  if (n === null) return `${plural.charAt(0).toUpperCase()}${plural.slice(1)} ilimitados`;
  if (n === 0) return `Sem ${plural} extras`;
  return `${n} ${n === 1 ? singular : plural}`;
}

function recursos(p: PlanoInfo): string[] {
  const lista = [
    limite(p.limiteFilhos, "filho", "filhos"),
    p.limiteMastersAdicionais === null
      ? "Responsáveis ilimitados"
      : p.limiteMastersAdicionais === 0
        ? "Só o responsável principal"
        : `${p.limiteMastersAdicionais} responsável extra`,
  ];
  if (p.permiteCategoriasCustomizadas) lista.push("Categorias personalizadas");
  if (p.permiteIntegracoesExternas) lista.push("Integrações externas");
  return lista;
}

function AssinaturaPage() {
  const qc = useQueryClient();
  const q = useQuery({ queryKey: ["assinatura"], queryFn: obterAssinatura });
  const [contratando, setContratando] = useState<PlanoInfo | null>(null);
  const [cancelando, setCancelando] = useState(false);

  const cancelar = useMutation({
    mutationFn: cancelarAssinatura,
    onSuccess: () => {
      toast.success("Assinatura cancelada.");
      setCancelando(false);
      qc.invalidateQueries({ queryKey: ["assinatura"] });
    },
    onError: (e) => toast.error(errMsg(e)),
  });

  const a = q.data;
  const temPago = a?.status === "Ativa" || a?.status === "Inadimplente" || a?.aguardandoConfirmacao;

  return (
    <>
      <PageHeader
        title="Assinatura"
        description="O plano da sua família, a próxima cobrança e as faturas anteriores."
      />

      {q.isError && <ErrorAlert title="Não foi possível carregar a assinatura" error={q.error} />}
      {q.isPending && <Skeleton className="h-40 w-full rounded-xl" />}

      {a && (
        <div className="grid gap-6">
          <Panel
            title="Plano atual"
            aside={
              a.status && (
                <StatusPill tone={STATUS[a.status].tom}>{STATUS[a.status].texto}</StatusPill>
              )
            }
          >
            <div className="px-5 pb-5">
              <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
                <span className="text-xl font-semibold tracking-tight">{a.planoAtual.nome}</span>
                <span className="text-muted-foreground">
                  {a.planoAtual.precoMensal > 0
                    ? `${formatBRL(a.planoAtual.precoMensal)} por mês`
                    : "Gratuito"}
                </span>
              </div>
              {a.status === "Ativa" && a.proximaCobranca && (
                <p className="mt-1 text-sm text-muted-foreground">
                  Próxima cobrança em {formatDate(a.proximaCobranca)}.
                </p>
              )}
              {a.aguardandoConfirmacao && (
                <p className="mt-1 text-sm text-muted-foreground">
                  Recebemos seu pedido e estamos esperando o banco confirmar o pagamento.
                </p>
              )}
              {a.status === "Inadimplente" && (
                <p className="mt-1 text-sm text-destructive">
                  A última cobrança foi recusada. O Pagar.me tenta de novo nos próximos dias; para
                  trocar de cartão, cancele e contrate o plano outra vez.
                </p>
              )}
              {!a.podeAlterar && (
                <p className="mt-3 text-sm text-muted-foreground">
                  Só o responsável financeiro da família altera o plano.
                </p>
              )}
              {a.podeAlterar && temPago && (
                <Button
                  variant="outline"
                  size="sm"
                  className="mt-4"
                  onClick={() => setCancelando(true)}
                >
                  Cancelar assinatura
                </Button>
              )}
            </div>
          </Panel>

          <Panel title="Planos">
            <ul className="divide-y border-t">
              {a.planosDisponiveis.map((p) => {
                const atual = p.codigo === a.planoAtual.codigo;
                return (
                  <li
                    key={p.codigo}
                    className="flex flex-col gap-3 px-5 py-4 sm:flex-row sm:items-center sm:justify-between"
                  >
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-baseline gap-x-3">
                        <span className="font-semibold">{p.nome}</span>
                        <span className="text-sm text-muted-foreground">
                          {p.precoMensal > 0 ? `${formatBRL(p.precoMensal)}/mês` : "Gratuito"}
                        </span>
                        {atual && <StatusPill tone="info">Seu plano</StatusPill>}
                      </div>
                      <p className="mt-1 text-sm text-muted-foreground">
                        {recursos(p).join(" · ")}
                      </p>
                    </div>
                    {!atual && p.precoMensal > 0 && a.podeAlterar && (
                      <Button
                        variant={temPago ? "outline" : "default"}
                        disabled={temPago}
                        title={
                          temPago ? "Cancele a assinatura atual para trocar de plano." : undefined
                        }
                        onClick={() => setContratando(p)}
                      >
                        Contratar
                      </Button>
                    )}
                  </li>
                );
              })}
            </ul>
            {temPago && a.podeAlterar && (
              <p className="border-t px-5 py-3 text-sm text-muted-foreground">
                Para trocar de plano, cancele a assinatura atual e contrate o novo.
              </p>
            )}
          </Panel>

          <Panel title="Cobranças">
            {a.cobrancas.length === 0 ? (
              <p className="border-t px-5 py-4 text-sm text-muted-foreground">
                Nenhuma cobrança ainda.
              </p>
            ) : (
              <ul className="divide-y border-t">
                {a.cobrancas.map((c) => (
                  <li key={c.id} className="flex items-center justify-between gap-3 px-5 py-3.5">
                    <div>
                      <div className="font-medium tabular-nums">{formatBRL(c.valor)}</div>
                      <div className="text-xs text-muted-foreground">
                        {formatDate(c.dataCobranca)}
                      </div>
                    </div>
                    <StatusPill tone={COBRANCA[c.status].tom}>
                      {COBRANCA[c.status].texto}
                    </StatusPill>
                  </li>
                ))}
              </ul>
            )}
          </Panel>
        </div>
      )}

      {contratando && (
        <CartaoDialog
          plano={contratando}
          onClose={() => setContratando(null)}
          onFeito={() => {
            setContratando(null);
            qc.invalidateQueries({ queryKey: ["assinatura"] });
          }}
        />
      )}

      <ConfirmDialog
        open={cancelando}
        onOpenChange={setCancelando}
        title="Cancelar a assinatura?"
        description="A família volta ao plano gratuito agora. Você pode contratar de novo quando quiser."
        confirmLabel="Cancelar assinatura"
        destructive
        pending={cancelar.isPending}
        onConfirm={() => cancelar.mutate()}
      />
    </>
  );
}

function CartaoDialog({
  plano,
  onClose,
  onFeito,
}: {
  plano: PlanoInfo;
  onClose: () => void;
  onFeito: () => void;
}) {
  const [numero, setNumero] = useState("");
  const [nome, setNome] = useState("");
  const [validade, setValidade] = useState("");
  const [cvv, setCvv] = useState("");
  const [erro, setErro] = useState<string | null>(null);

  const m = useMutation({
    mutationFn: async () => {
      const token = await tokenizarCartao({ numero, nome, validade, cvv });
      return contratarPlano(plano.codigo, token);
    },
    onSuccess: (r) => {
      toast.success(
        r.aguardandoConfirmacao
          ? "Pedido enviado. Aguardando a confirmação do pagamento."
          : `Plano ${plano.nome} contratado.`,
      );
      onFeito();
    },
    onError: (e) => setErro(errMsg(e)),
  });

  const semChave = !PAGARME_PUBLIC_KEY;
  const valido =
    numero.replace(/\D/g, "").length >= 13 &&
    nome.trim().length >= 3 &&
    /^\d{2}\/\d{2,4}$/.test(validade.trim()) &&
    /^\d{3,4}$/.test(cvv);

  function enviar(e: FormEvent) {
    e.preventDefault();
    setErro(null);
    m.mutate();
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !m.isPending && onClose()}>
      <DialogContent>
        <form onSubmit={enviar} className="grid gap-4">
          <DialogHeader>
            <DialogTitle>
              Contratar {plano.nome} · {formatBRL(plano.precoMensal)}/mês
            </DialogTitle>
            <DialogDescription>
              Cobrança mensal no cartão de crédito. Os dados do cartão vão direto para o Pagar.me e
              não passam pelos nossos servidores.
            </DialogDescription>
          </DialogHeader>

          {semChave && (
            <p className="rounded-lg bg-warning-soft px-3 py-2 text-sm text-warning-foreground dark:text-warning">
              O pagamento ainda não foi habilitado neste ambiente.
            </p>
          )}

          <Field label="Número do cartão" htmlFor="cc-numero">
            <Input
              id="cc-numero"
              inputMode="numeric"
              autoComplete="cc-number"
              placeholder="0000 0000 0000 0000"
              value={numero}
              onChange={(e) => setNumero(e.target.value)}
            />
          </Field>
          <Field label="Nome impresso no cartão" htmlFor="cc-nome">
            <Input
              id="cc-nome"
              autoComplete="cc-name"
              value={nome}
              onChange={(e) => setNome(e.target.value)}
            />
          </Field>
          <div className="grid grid-cols-2 gap-3">
            <Field label="Validade (MM/AA)" htmlFor="cc-validade">
              <Input
                id="cc-validade"
                inputMode="numeric"
                autoComplete="cc-exp"
                placeholder="12/30"
                value={validade}
                onChange={(e) => setValidade(e.target.value)}
              />
            </Field>
            <Field label="CVV" htmlFor="cc-cvv">
              <Input
                id="cc-cvv"
                inputMode="numeric"
                autoComplete="cc-csc"
                maxLength={4}
                value={cvv}
                onChange={(e) => setCvv(e.target.value)}
              />
            </Field>
          </div>

          {erro && (
            <p role="alert" className="text-sm text-destructive">
              {erro}
            </p>
          )}

          <DialogFooter className="items-center sm:justify-between">
            <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
              <Lock className="size-3.5" /> Pagamento processado pelo Pagar.me
            </span>
            <div className="flex gap-2">
              <Button type="button" variant="outline" onClick={onClose} disabled={m.isPending}>
                Voltar
              </Button>
              <Button type="submit" disabled={semChave || !valido || m.isPending}>
                {m.isPending ? (
                  <Loader2 className="size-4 animate-spin" />
                ) : (
                  <Check className="size-4" />
                )}
                Pagar {formatBRL(plano.precoMensal)}
              </Button>
            </div>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
