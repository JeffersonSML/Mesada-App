import { createFileRoute } from "@tanstack/react-router";
import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Bar, BarChart, CartesianGrid, Tooltip, XAxis, YAxis } from "recharts";
import { PageHeader } from "@/components/app/PageHeader";
import { Panel } from "@/components/app/kit";
import { AlternarTabela, Tabela } from "@/components/app/viz";
import { ChartContainer } from "@/components/ui/chart";
import { Skeleton } from "@/components/ui/skeleton";
import { ErroPainel, ASSINATURA } from "@/components/admin/painel";
import { metricasAdmin, type MetricasAdmin, type StatusAssinatura } from "@/lib/admin-api";
import { formatBRL } from "@/lib/api";

export const Route = createFileRoute("/admin/_painel/metricas")({
  head: () => ({
    meta: [
      { title: "Visão geral — Administração MesadApp" },
      {
        name: "description",
        content: "Famílias, receita recorrente, churn e suporte do MesadApp.",
      },
      { name: "robots", content: "noindex" },
    ],
  }),
  component: MetricasPage,
});

const MESES = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];
const mesRotulo = (ym: string) => MESES[Number(ym.slice(5, 7)) - 1] ?? ym;
const pct = (v: number) => `${(v * 100).toLocaleString("pt-BR", { maximumFractionDigits: 1 })}%`;
const ORDEM: StatusAssinatura[] = ["Ativa", "Trial", "Inadimplente", "Cancelada"];

function MetricasPage() {
  const q = useQuery({ queryKey: ["admin", "metricas"], queryFn: metricasAdmin });

  return (
    <div>
      <PageHeader
        title="Visão geral"
        description="Como está o MesadApp hoje: famílias, receita recorrente e suporte."
      />
      {q.isPending && <Skeleton className="h-48 w-full rounded-xl" />}
      {q.isError && <ErroPainel title="Não foi possível carregar as métricas" error={q.error} />}
      {q.data && <Conteudo m={q.data} />}
    </div>
  );
}

function Conteudo({ m }: { m: MetricasAdmin }) {
  const totalAssin = ORDEM.reduce((s, k) => s + (m.assinaturasPorStatus[k] ?? 0), 0);
  return (
    <div className="grid gap-5">
      <dl className="grid grid-cols-2 gap-x-6 gap-y-4 rounded-xl border bg-card px-5 py-4 shadow-soft lg:grid-cols-4">
        <Numero
          rotulo="Famílias ativas"
          valor={String(m.familiasAtivas)}
          nota={
            m.familiasSuspensas > 0
              ? `${m.familiasSuspensas} suspensa${m.familiasSuspensas > 1 ? "s" : ""}`
              : "nenhuma suspensa"
          }
        />
        <Numero
          rotulo="Receita mensal (MRR)"
          valor={formatBRL(m.mrr)}
          nota="só assinaturas ativas"
        />
        <Numero
          rotulo="Churn em 30 dias"
          valor={m.churn === null ? "—" : pct(m.churn)}
          nota={
            m.churn === null
              ? "sem base para calcular"
              : `${m.canceladasUltimos30Dias} cancelada${m.canceladasUltimos30Dias === 1 ? "" : "s"}`
          }
        />
        <Numero
          rotulo="Tickets em aberto"
          valor={String(m.ticketsAbertos)}
          nota="abertos ou em andamento"
        />
      </dl>

      <div className="grid items-start gap-5 lg:grid-cols-[3fr_2fr]">
        <Crescimento dados={m.crescimento} />
        <Panel
          title="Assinaturas por situação"
          aside={
            <span className="text-sm text-muted-foreground tabular-nums">
              {totalAssin} no total
            </span>
          }
        >
          <ul className="grid gap-3 px-5 pb-5">
            {ORDEM.map((k) => {
              const n = m.assinaturasPorStatus[k] ?? 0;
              return (
                <li key={k} className="grid gap-1.5">
                  <div className="flex items-baseline justify-between text-sm">
                    <span>{ASSINATURA[k].rotulo}</span>
                    <span className="font-medium tabular-nums">{n}</span>
                  </div>
                  <div className="h-2 overflow-hidden rounded-full bg-muted" aria-hidden="true">
                    <div
                      className="h-full rounded-full"
                      style={{
                        width: `${totalAssin ? (n / totalAssin) * 100 : 0}%`,
                        background: "var(--viz-1)",
                      }}
                    />
                  </div>
                </li>
              );
            })}
          </ul>
        </Panel>
      </div>

      <div className="grid max-w-3xl gap-1 text-sm text-muted-foreground">
        <p>
          Como contamos: o MRR soma o preço mensal dos planos das assinaturas ativas (período de
          teste e inadimplentes ficam de fora). O churn divide as assinaturas canceladas nos últimos
          30 dias pela soma de ativas e canceladas nesse período.
        </p>
        <p className="tabular-nums">
          {m.totalMasters} responsáve{m.totalMasters === 1 ? "l" : "is"} e {m.totalFilhos} filho
          {m.totalFilhos === 1 ? "" : "s"} cadastrados.
        </p>
      </div>
    </div>
  );
}

function Numero({ rotulo, valor, nota }: { rotulo: string; valor: string; nota: string }) {
  return (
    <div>
      <dt className="text-sm text-muted-foreground">{rotulo}</dt>
      <dd className="mt-1 text-2xl font-semibold tabular-nums tracking-tight">{valor}</dd>
      <dd className="text-xs text-muted-foreground">{nota}</dd>
    </div>
  );
}

function Crescimento({ dados }: { dados: MetricasAdmin["crescimento"] }) {
  const [tabela, setTabela] = useState(false);
  const pontos = dados.map((d) => ({
    rotulo: mesRotulo(d.mes),
    mes: d.mes,
    novas: d.novasFamilias,
  }));
  const total = pontos.reduce((s, p) => s + p.novas, 0);
  return (
    <Panel
      title="Novas famílias por mês"
      aside={
        <span className="flex items-center gap-2">
          <span className="text-sm text-muted-foreground tabular-nums">{total} em 6 meses</span>
          <AlternarTabela ativo={tabela} onClick={() => setTabela((v) => !v)} />
        </span>
      }
    >
      {tabela ? (
        <Tabela
          colunas={["Mês", "Novas famílias"]}
          linhas={pontos.map((p) => [`${p.rotulo}/${p.mes.slice(0, 4)}`, String(p.novas)])}
        />
      ) : (
        <div className="px-3 pb-4">
          <ChartContainer
            config={{ novas: { label: "Novas famílias", color: "var(--viz-1)" } }}
            className="aspect-auto h-56 w-full"
          >
            <BarChart
              data={pontos}
              margin={{ top: 8, right: 8, bottom: 0, left: 0 }}
              accessibilityLayer
            >
              <CartesianGrid vertical={false} stroke="var(--border)" />
              <XAxis
                dataKey="rotulo"
                tickLine={false}
                axisLine={false}
                tickMargin={8}
                tick={{ fill: "var(--muted-foreground)", fontSize: 12 }}
              />
              <YAxis
                allowDecimals={false}
                tickLine={false}
                axisLine={false}
                width={28}
                tick={{ fill: "var(--muted-foreground)", fontSize: 12 }}
              />
              <Tooltip
                cursor={{ fill: "var(--muted)", opacity: 0.6 }}
                content={({ active, payload }) =>
                  active && payload?.[0] ? (
                    <div className="rounded-lg border bg-popover px-3 py-2 text-sm shadow-md">
                      <div className="text-muted-foreground">{String(payload[0].payload.mes)}</div>
                      <div className="font-semibold tabular-nums">
                        {String(payload[0].value)} novas famílias
                      </div>
                    </div>
                  ) : null
                }
              />
              <Bar dataKey="novas" fill="var(--viz-1)" barSize={28} radius={[4, 4, 0, 0]} />
            </BarChart>
          </ChartContainer>
        </div>
      )}
    </Panel>
  );
}
