import { createFileRoute } from "@tanstack/react-router";
import { useQueries, useQuery } from "@tanstack/react-query";
import { useEffect, useMemo, useState, type ReactNode } from "react";
import { BarChart3, Table2 } from "lucide-react";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Line,
  LineChart,
  ReferenceLine,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { PageHeader } from "@/components/app/PageHeader";
import { ChildAvatar, Panel, StatusPill } from "@/components/app/kit";
import { EmptyState, ErrorAlert } from "@/components/app/common";
import { Button } from "@/components/ui/button";
import { ChartContainer } from "@/components/ui/chart";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { formatBRL, formatDate, historicoCiclos, listarFilhos, type CicloFechado } from "@/lib/api";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/_app/graficos")({
  head: () => ({
    meta: [
      { title: "Gráficos de Desempenho — MesadApp" },
      {
        name: "description",
        content: "Evolução do valor recebido, bônus, multas e dívida de cada filho ciclo a ciclo.",
      },
      { property: "og:title", content: "Gráficos de Desempenho — MesadApp" },
      {
        property: "og:description",
        content: "Evolução do valor recebido, bônus, multas e dívida de cada filho ciclo a ciclo.",
      },
    ],
  }),
  component: GraficosPage,
});

const MESES = ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];
const PERIODOS = [
  { v: "6", rotulo: "Últimos 6 ciclos", n: 6 },
  { v: "12", rotulo: "Últimos 12 ciclos", n: 12 },
  { v: "todos", rotulo: "Todos os ciclos", n: Infinity },
];

interface Ponto {
  id: string;
  rotulo: string;
  periodo: string;
  mesada: number;
  bonus: number;
  multas: number;
  valorFinal: number;
  divida: number;
}

function paraPontos(ciclos: CicloFechado[], mensal: boolean, n: number): Ponto[] {
  return [...ciclos]
    .sort((a, b) => a.dataFim.localeCompare(b.dataFim))
    .slice(-n)
    .map((c) => {
      const [y = "", m = "01", d = "01"] = c.dataFim.slice(0, 10).split("-");
      return {
        id: c.id,
        rotulo: mensal ? `${MESES[Number(m) - 1]}/${y.slice(2)}` : `${d}/${m}`,
        periodo: `${formatDate(c.dataInicio)} – ${formatDate(c.dataFim)}`,
        mesada: c.mesadaBase,
        bonus: c.somaBonus,
        multas: c.somaMultas,
        valorFinal: c.valorFinal,
        divida: c.saldoDevedorResultante,
      };
    });
}

const media = (xs: number[]) => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : 0);
const eixoBRL = (v: number) => `${v < 0 ? "−" : ""}R$ ${Math.abs(v).toLocaleString("pt-BR")}`;

const EIXO = { fill: "var(--muted-foreground)", fontSize: 12 } as const;
const MARGEM = { top: 24, right: 8, bottom: 0, left: 0 };

function GraficosPage() {
  const filhos = useQuery({ queryKey: ["filhos"], queryFn: listarFilhos });
  const lista = filhos.data ?? [];
  const [uid, setUid] = useState("");
  const [periodo, setPeriodo] = useState("12");
  useEffect(() => {
    if (!uid && lista[0]) setUid(lista[0].id);
  }, [lista, uid]);

  const hists = useQueries({
    queries: lista.map((f) => ({
      queryKey: ["ciclo-hist", f.id],
      queryFn: () => historicoCiclos(f.id),
    })),
  });
  const n = PERIODOS.find((p) => p.v === periodo)?.n ?? 12;
  const idx = lista.findIndex((f) => f.id === uid);
  const filho = lista[idx];
  const hist = hists[idx];
  const pontos = useMemo(
    () => (hist?.data && filho ? paraPontos(hist.data, filho.cicloFechamento === "Mensal", n) : []),
    [hist?.data, filho, n],
  );

  const comparativo = useMemo(
    () =>
      lista
        .map((f, i) => {
          const p = hists[i]?.data ? paraPontos(hists[i].data!, true, n) : [];
          return {
            id: f.id,
            nome: f.apelido || f.nome,
            ciclos: p.length,
            media: media(p.map((x) => x.valorFinal)),
          };
        })
        .filter((c) => c.ciclos > 0)
        .sort((a, b) => b.media - a.media),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [lista, hists.map((h) => h.dataUpdatedAt).join(), n],
  );

  return (
    <>
      <PageHeader
        title="Gráficos de Desempenho"
        description="Evolução de cada filho nos ciclos já fechados: valor recebido, bônus, multas e dívida."
      />
      {filhos.isError && (
        <ErrorAlert title="Não foi possível carregar os filhos" error={filhos.error} />
      )}
      {filhos.isPending ? (
        <Skeleton className="h-64 rounded-xl" />
      ) : lista.length === 0 ? (
        <EmptyState
          icon={BarChart3}
          title="Nenhum filho cadastrado"
          text="Cadastre um filho para acompanhar a evolução."
        />
      ) : (
        <>
          <div className="mb-4 flex flex-wrap items-center gap-x-4 gap-y-3">
            <Tabs
              value={uid}
              onValueChange={setUid}
              className="-mx-1 max-w-full overflow-x-auto p-1"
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
            <Select value={periodo} onValueChange={setPeriodo}>
              <SelectTrigger className="w-52" aria-label="Período analisado">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {PERIODOS.map((p) => (
                  <SelectItem key={p.v} value={p.v}>
                    {p.rotulo}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          {hist?.isError ? (
            <ErrorAlert title="Não foi possível carregar o histórico" error={hist.error} />
          ) : !hist || hist.isPending ? (
            <Skeleton className="h-64 rounded-xl" />
          ) : pontos.length < 2 ? (
            <Panel title="Ainda não há evolução para mostrar">
              <p className="px-5 pb-5 text-sm text-muted-foreground">
                {pontos.length === 0
                  ? `${filho?.apelido || filho?.nome} ainda não tem ciclos fechados.`
                  : `${filho?.apelido || filho?.nome} tem só um ciclo fechado.`}{" "}
                Os gráficos aparecem a partir do segundo ciclo fechado, em Extrato e Histórico.
              </p>
            </Panel>
          ) : (
            <Painel
              pontos={pontos}
              nome={filho?.apelido || filho?.nome || ""}
              comparativo={comparativo}
              uid={uid}
            />
          )}
        </>
      )}
    </>
  );
}

function Painel({
  pontos,
  nome,
  comparativo,
  uid,
}: {
  pontos: Ponto[];
  nome: string;
  comparativo: { id: string; nome: string; ciclos: number; media: number }[];
  uid: string;
}) {
  const mediaFinal = media(pontos.map((p) => p.valorFinal));
  const totalBonus = pontos.reduce((a, p) => a + p.bonus, 0);
  const totalMultas = pontos.reduce((a, p) => a + p.multas, 0);
  const temDivida = pontos.some((p) => p.divida > 0);
  const ultimo = pontos.length - 1;
  const dividaFinal = pontos[ultimo]?.divida ?? 0;
  const dBonus = pontos.map((p) => ({ ...p, multasNeg: -p.multas }));

  return (
    <div className="grid gap-6">
      <Panel
        title={`Resumo de ${nome}`}
        aside={
          <span className="text-sm text-muted-foreground">{pontos.length} ciclos fechados</span>
        }
      >
        <dl className="grid grid-cols-2 gap-px border-t bg-border sm:grid-cols-4">
          <Resumo rotulo="Média do valor final" valor={formatBRL(mediaFinal)} />
          <Resumo rotulo="Bônus somados" valor={formatBRL(totalBonus)} />
          <Resumo rotulo="Multas somadas" valor={formatBRL(totalMultas)} />
          <Resumo
            rotulo="Dívida ao fim do último ciclo"
            valor={dividaFinal > 0 ? formatBRL(dividaFinal) : "Sem dívida"}
          />
        </dl>
      </Panel>

      <div className="grid items-start gap-6 lg:grid-cols-2">
        <GraficoPanel
          key={`valor-${uid}`}
          titulo="Valor final por ciclo"
          descricao={`Valor final de cada ciclo de ${nome}, com a média do período.`}
          legenda={<LegendaLinha rotulo={`Média do período: ${formatBRL(mediaFinal)}`} />}
          colunas={[
            ["Período", (p) => p.periodo],
            ["Valor final", (p) => formatBRL(p.valorFinal)],
          ]}
          pontos={pontos}
        >
          <ChartContainer
            config={{ valorFinal: { label: "Valor final", color: "var(--viz-1)" } }}
            className="aspect-auto h-64 w-full"
          >
            <BarChart data={pontos} margin={MARGEM} accessibilityLayer>
              <CartesianGrid vertical={false} stroke="var(--border)" />
              <XAxis
                dataKey="rotulo"
                interval={pontos.length <= 8 ? 0 : "preserveStartEnd"}
                minTickGap={4}
                tickLine={false}
                axisLine={false}
                tick={EIXO}
                tickMargin={8}
              />
              <YAxis
                tickLine={false}
                axisLine={false}
                tick={EIXO}
                tickFormatter={eixoBRL}
                width={64}
                domain={[0, "auto"]}
              />
              <ReferenceLine
                y={mediaFinal}
                stroke="var(--muted-foreground)"
                strokeWidth={1.5}
                strokeDasharray="6 4"
              />
              <Tooltip
                cursor={{ fill: "var(--muted)", opacity: 0.6 }}
                content={
                  <Dica
                    itens={[{ chave: "valorFinal", rotulo: "Valor final", cor: "var(--viz-1)" }]}
                  />
                }
              />
              <Bar
                dataKey="valorFinal"
                fill="var(--viz-1)"
                barSize={20}
                radius={[4, 4, 0, 0]}
                isAnimationActive={false}
                label={(p: {
                  x: number;
                  y: number;
                  width: number;
                  index: number;
                  value: number;
                }) =>
                  p.index === ultimo ? (
                    <text
                      x={p.x + p.width / 2}
                      y={p.y - 8}
                      textAnchor="middle"
                      fill="var(--foreground)"
                      fontSize={12}
                      fontWeight={600}
                    >
                      {formatBRL(p.value)}
                    </text>
                  ) : (
                    <g />
                  )
                }
              />
            </BarChart>
          </ChartContainer>
        </GraficoPanel>

        <GraficoPanel
          key={`bm-${uid}`}
          titulo="Bônus e multas por ciclo"
          descricao="Bônus de tarefas acima da linha de zero e multas abaixo."
          legenda={
            <>
              <LegendaCor cor="var(--viz-1)" rotulo="Bônus" />
              <LegendaCor cor="var(--viz-2)" rotulo="Multas" />
            </>
          }
          colunas={[
            ["Período", (p) => p.periodo],
            ["Bônus", (p) => formatBRL(p.bonus)],
            ["Multas", (p) => formatBRL(p.multas)],
          ]}
          pontos={pontos}
        >
          <ChartContainer
            config={{
              bonus: { label: "Bônus", color: "var(--viz-1)" },
              multasNeg: { label: "Multas", color: "var(--viz-2)" },
            }}
            className="aspect-auto h-64 w-full"
          >
            <BarChart
              data={dBonus}
              margin={{ ...MARGEM, top: 8 }}
              stackOffset="sign"
              accessibilityLayer
            >
              <CartesianGrid vertical={false} stroke="var(--border)" />
              <XAxis
                dataKey="rotulo"
                interval={pontos.length <= 8 ? 0 : "preserveStartEnd"}
                minTickGap={4}
                tickLine={false}
                axisLine={false}
                tick={EIXO}
                tickMargin={8}
              />
              <YAxis
                tickLine={false}
                axisLine={false}
                tick={EIXO}
                tickFormatter={eixoBRL}
                width={64}
              />
              <ReferenceLine y={0} stroke="var(--muted-foreground)" strokeWidth={1} />
              <Tooltip
                cursor={{ fill: "var(--muted)", opacity: 0.6 }}
                content={
                  <Dica
                    itens={[
                      { chave: "bonus", rotulo: "Bônus", cor: "var(--viz-1)" },
                      { chave: "multas", rotulo: "Multas", cor: "var(--viz-2)" },
                    ]}
                  />
                }
              />
              <Bar
                dataKey="bonus"
                stackId="s"
                fill="var(--viz-1)"
                barSize={20}
                radius={[4, 4, 0, 0]}
                isAnimationActive={false}
              />
              <Bar
                dataKey="multasNeg"
                stackId="s"
                fill="var(--viz-2)"
                barSize={20}
                radius={[4, 4, 0, 0]}
                isAnimationActive={false}
              />
            </BarChart>
          </ChartContainer>
        </GraficoPanel>

        {temDivida ? (
          <GraficoPanel
            key={`div-${uid}`}
            titulo="Dívida ao fim de cada ciclo"
            descricao={`Saldo devedor de ${nome} que passou para o ciclo seguinte.`}
            colunas={[
              ["Período", (p) => p.periodo],
              ["Dívida resultante", (p) => (p.divida > 0 ? formatBRL(p.divida) : "Sem dívida")],
            ]}
            pontos={pontos}
          >
            <ChartContainer
              config={{ divida: { label: "Dívida", color: "var(--viz-3)" } }}
              className="aspect-auto h-64 w-full"
            >
              <LineChart data={pontos} margin={MARGEM} accessibilityLayer>
                <CartesianGrid vertical={false} stroke="var(--border)" />
                <XAxis
                  dataKey="rotulo"
                  interval={pontos.length <= 8 ? 0 : "preserveStartEnd"}
                  minTickGap={4}
                  tickLine={false}
                  axisLine={false}
                  tick={EIXO}
                  tickMargin={8}
                />
                <YAxis
                  tickLine={false}
                  axisLine={false}
                  tick={EIXO}
                  tickFormatter={eixoBRL}
                  width={64}
                  domain={[0, "auto"]}
                />
                <Tooltip
                  cursor={{ stroke: "var(--muted-foreground)", strokeWidth: 1 }}
                  content={
                    <Dica itens={[{ chave: "divida", rotulo: "Dívida", cor: "var(--viz-3)" }]} />
                  }
                />
                <Line
                  dataKey="divida"
                  type="linear"
                  stroke="var(--viz-3)"
                  strokeWidth={2}
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  dot={{ r: 4, fill: "var(--viz-3)", stroke: "var(--card)", strokeWidth: 2 }}
                  activeDot={{ r: 5, fill: "var(--viz-3)", stroke: "var(--card)", strokeWidth: 2 }}
                  isAnimationActive={false}
                />
              </LineChart>
            </ChartContainer>
          </GraficoPanel>
        ) : (
          <Panel title="Dívida ao fim de cada ciclo">
            <div className="flex items-center gap-3 border-t px-5 py-6">
              <StatusPill tone="ok">Sem dívida</StatusPill>
              <p className="text-sm text-muted-foreground">
                {nome} não terminou nenhum dos {pontos.length} ciclos analisados com saldo devedor.
              </p>
            </div>
          </Panel>
        )}

        {comparativo.length >= 2 && <ComparativoPanel key={`cmp-${uid}`} dados={comparativo} />}
      </div>
    </div>
  );
}

function ComparativoPanel({
  dados,
}: {
  dados: { id: string; nome: string; ciclos: number; media: number }[];
}) {
  const [tabela, setTabela] = useState(false);
  const max = Math.max(...dados.map((d) => d.media), 1);
  return (
    <Panel
      title="Comparativo entre filhos"
      aside={<AlternarTabela ativo={tabela} onClick={() => setTabela((t) => !t)} />}
    >
      <p className="px-5 pb-3 text-sm text-muted-foreground">
        Média do valor final por ciclo, no período escolhido.
      </p>
      {tabela ? (
        <Tabela
          colunas={["Filho", "Ciclos", "Média do valor final"]}
          linhas={dados.map((d) => [d.nome, String(d.ciclos), formatBRL(d.media)])}
        />
      ) : (
        <ul className="grid gap-3 border-t px-5 py-4">
          {dados.map((d) => (
            <li
              key={d.id}
              className="grid grid-cols-[5.5rem_minmax(0,1fr)_auto] items-center gap-3 text-sm"
            >
              <span className="truncate">{d.nome}</span>
              <span
                className="h-5"
                role="img"
                aria-label={`${d.nome}: média de ${formatBRL(d.media)} em ${d.ciclos} ciclos`}
              >
                <span
                  className="block h-5 rounded-r-[4px] bg-[var(--viz-1)]"
                  style={{ width: `${Math.max((d.media / max) * 100, 2)}%` }}
                />
              </span>
              <span className="w-24 text-right font-medium tabular-nums">{formatBRL(d.media)}</span>
            </li>
          ))}
        </ul>
      )}
    </Panel>
  );
}

function GraficoPanel({
  titulo,
  descricao,
  legenda,
  children,
  colunas,
  pontos,
}: {
  titulo: string;
  descricao: string;
  legenda?: ReactNode;
  children: ReactNode;
  colunas: [string, (p: Ponto) => string][];
  pontos: Ponto[];
}) {
  const [tabela, setTabela] = useState(false);
  return (
    <Panel
      title={titulo}
      aside={<AlternarTabela ativo={tabela} onClick={() => setTabela((t) => !t)} />}
    >
      <p className="px-5 text-sm text-muted-foreground">{descricao}</p>
      {legenda && (
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 px-5 pt-3 text-sm">
          {legenda}
        </div>
      )}
      {tabela ? (
        <div className="mt-3">
          <Tabela
            colunas={colunas.map((c) => c[0])}
            linhas={pontos.map((p) => colunas.map((c) => c[1](p)))}
          />
        </div>
      ) : (
        <div
          className="px-3 pb-4 pt-3"
          role="img"
          aria-label={`${titulo}: ${pontos.map((p) => `${p.rotulo} ${colunas[1]?.[1](p) ?? ""}`).join("; ")}`}
        >
          {children}
        </div>
      )}
    </Panel>
  );
}

function AlternarTabela({ ativo, onClick }: { ativo: boolean; onClick: () => void }) {
  return (
    <Button
      variant="ghost"
      size="sm"
      className="h-9 text-muted-foreground"
      aria-pressed={ativo}
      onClick={onClick}
    >
      {ativo ? <BarChart3 className="size-4" /> : <Table2 className="size-4" />}
      {ativo ? "Ver gráfico" : "Ver tabela"}
    </Button>
  );
}

function Tabela({ colunas, linhas }: { colunas: string[]; linhas: string[][] }) {
  return (
    <div className="overflow-x-auto border-t">
      <Table>
        <TableHeader>
          <TableRow>
            {colunas.map((c, i) => (
              <TableHead
                key={c}
                className={cn(i === 0 ? "pl-5" : "text-right", i === colunas.length - 1 && "pr-5")}
              >
                {c}
              </TableHead>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {linhas.map((l, r) => (
            <TableRow key={r}>
              {l.map((v, i) => (
                <TableCell
                  key={i}
                  className={cn(
                    "tabular-nums",
                    i === 0 ? "whitespace-nowrap pl-5" : "text-right",
                    i === l.length - 1 && "pr-5",
                  )}
                >
                  {v}
                </TableCell>
              ))}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

function Resumo({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div className="bg-card px-5 py-4">
      <dt className="text-sm text-muted-foreground">{rotulo}</dt>
      <dd className="mt-0.5 text-lg font-semibold tracking-tight">{valor}</dd>
    </div>
  );
}

function LegendaCor({ cor, rotulo }: { cor: string; rotulo: string }) {
  return (
    <span className="inline-flex items-center gap-2 text-muted-foreground">
      <span className="size-2.5 rounded-[3px]" style={{ background: cor }} aria-hidden />
      {rotulo}
    </span>
  );
}

function LegendaLinha({ rotulo }: { rotulo: string }) {
  return (
    <span className="inline-flex items-center gap-2 text-muted-foreground">
      <svg width="20" height="4" aria-hidden>
        <line
          x1="0"
          y1="2"
          x2="20"
          y2="2"
          stroke="var(--muted-foreground)"
          strokeWidth="1.5"
          strokeDasharray="6 4"
        />
      </svg>
      {rotulo}
    </span>
  );
}

function Dica({
  active,
  payload,
  itens,
}: {
  active?: boolean;
  payload?: { payload: Ponto }[];
  itens: { chave: keyof Ponto; rotulo: string; cor: string }[];
}) {
  if (!active || !payload?.length) return null;
  const d = payload[0]?.payload;
  if (!d) return null;
  return (
    <div className="min-w-44 rounded-lg border bg-popover px-3 py-2 text-sm shadow-lg">
      <div className="mb-1.5 text-xs text-muted-foreground">{d.periodo}</div>
      {itens.map((it) => (
        <div key={it.chave} className="flex items-center justify-between gap-4 py-0.5">
          <span className="inline-flex items-center gap-2 text-muted-foreground">
            <span className="h-0.5 w-3 rounded-full" style={{ background: it.cor }} aria-hidden />
            {it.rotulo}
          </span>
          <span className="font-semibold tabular-nums">{formatBRL(Number(d[it.chave]))}</span>
        </div>
      ))}
    </div>
  );
}
