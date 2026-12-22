import { Link, createFileRoute } from "@tanstack/react-router";
import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { CreditCard } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { EmptyState } from "@/components/app/common";
import { Panel } from "@/components/app/kit";
import { Skeleton } from "@/components/ui/skeleton";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { ASSINATURA, COBRANCA, ErroPainel, Pilula } from "@/components/admin/painel";
import {
  assinaturasAdmin,
  planosAdmin,
  type AssinaturaAdminItem,
  type PlanoAdminItem,
  type StatusAssinatura,
} from "@/lib/admin-api";
import { formatBRL, formatDate } from "@/lib/api";

export const Route = createFileRoute("/admin/_painel/assinaturas")({
  head: () => ({
    meta: [
      { title: "Assinaturas — Administração MesadApp" },
      {
        name: "description",
        content: "Planos e assinaturas das famílias: situação, próxima cobrança e última cobrança.",
      },
      { name: "robots", content: "noindex" },
    ],
  }),
  component: AssinaturasPage,
});

const FILTROS: { valor: "todas" | StatusAssinatura; rotulo: string }[] = [
  { valor: "todas", rotulo: "Todas" },
  { valor: "Ativa", rotulo: "Ativas" },
  { valor: "Trial", rotulo: "Em teste" },
  { valor: "Inadimplente", rotulo: "Inadimplentes" },
  { valor: "Cancelada", rotulo: "Canceladas" },
];

const limite = (n: number | null, singular: string, plural: string) =>
  n === null ? `${plural} ilimitados` : `${n} ${n === 1 ? singular : plural}`;

function AssinaturasPage() {
  const [filtro, setFiltro] = useState<"todas" | StatusAssinatura>("todas");
  const planos = useQuery({ queryKey: ["admin", "planos"], queryFn: planosAdmin });
  const q = useQuery({
    queryKey: ["admin", "assinaturas", filtro],
    queryFn: () => assinaturasAdmin(filtro === "todas" ? undefined : filtro),
    placeholderData: (prev) => prev,
  });

  return (
    <div>
      <PageHeader
        title="Assinaturas"
        description="Planos oferecidos e a situação de cada assinatura. Somente leitura: a cobrança automática entra com o provedor de pagamento."
      />

      {planos.data && <Planos itens={planos.data} />}

      <div className="mb-4 mt-6 overflow-x-auto">
        <Tabs value={filtro} onValueChange={(v) => setFiltro(v as typeof filtro)}>
          <TabsList aria-label="Situação da assinatura">
            {FILTROS.map((f) => (
              <TabsTrigger key={f.valor} value={f.valor}>
                {f.rotulo}
              </TabsTrigger>
            ))}
          </TabsList>
        </Tabs>
      </div>

      {q.isPending && <Skeleton className="h-56 w-full rounded-xl" />}
      {q.isError && <ErroPainel title="Não foi possível carregar as assinaturas" error={q.error} />}
      {q.data &&
        (q.data.length === 0 ? (
          <EmptyState
            icon={CreditCard}
            title="Nenhuma assinatura aqui"
            text={
              filtro === "todas"
                ? "Quando uma família assinar, ela aparece nesta lista."
                : "Nenhuma assinatura está nesta situação."
            }
          />
        ) : (
          <>
            <Tabela itens={q.data} />
            <Lista itens={q.data} />
          </>
        ))}
    </div>
  );
}

function Planos({ itens }: { itens: PlanoAdminItem[] }) {
  return (
    <Panel
      title="Planos"
      aside={
        <span className="text-sm text-muted-foreground">
          Definidos no banco; edição ainda não está no painel.
        </span>
      }
    >
      <ul className="grid divide-y border-t md:grid-cols-3 md:divide-x md:divide-y-0">
        {itens.map((p) => (
          <li key={p.id} className="px-5 py-4">
            <div className="flex items-baseline justify-between gap-3">
              <span className="font-semibold">{p.nome}</span>
              <span className="tabular-nums">
                {p.precoMensal > 0 ? `${formatBRL(p.precoMensal)}/mês` : "Grátis"}
              </span>
            </div>
            <p className="mt-1 text-sm text-muted-foreground">
              {limite(p.limiteFilhos, "filho", "filhos")} ·{" "}
              {limite(p.limiteMastersAdicionais, "responsável extra", "responsáveis extras")}
            </p>
            {!p.ativo && <p className="mt-1 text-sm text-muted-foreground">Plano desativado</p>}
          </li>
        ))}
      </ul>
    </Panel>
  );
}

const data = (iso: string | null) => (iso ? formatDate(iso) : "—");

function Tabela({ itens }: { itens: AssinaturaAdminItem[] }) {
  return (
    <div className="hidden overflow-hidden rounded-xl border bg-card shadow-soft md:block">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="pl-5">Família</TableHead>
            <TableHead>Plano</TableHead>
            <TableHead>Situação</TableHead>
            <TableHead>Início</TableHead>
            <TableHead>Próxima cobrança</TableHead>
            <TableHead className="pr-5">Última cobrança</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {itens.map((a) => (
            <TableRow key={a.id}>
              <TableCell className="pl-5 font-medium">
                <Link
                  to="/admin/familias/$id"
                  params={{ id: a.familiaId }}
                  className="hover:underline focus-visible:underline"
                >
                  {a.nomeFamilia}
                </Link>
              </TableCell>
              <TableCell>{a.planoNome}</TableCell>
              <TableCell>
                <Pilula mapa={ASSINATURA} valor={a.status} />
              </TableCell>
              <TableCell className="tabular-nums text-muted-foreground">
                {data(a.dataInicio)}
              </TableCell>
              <TableCell className="tabular-nums text-muted-foreground">
                {data(a.proximaCobranca)}
              </TableCell>
              <TableCell className="pr-5">
                {a.ultimaCobranca ? (
                  <Pilula mapa={COBRANCA} valor={a.ultimaCobranca} />
                ) : (
                  <span className="text-muted-foreground">—</span>
                )}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

function Lista({ itens }: { itens: AssinaturaAdminItem[] }) {
  return (
    <ul className="divide-y rounded-xl border bg-card shadow-soft md:hidden">
      {itens.map((a) => (
        <li key={a.id}>
          <Link
            to="/admin/familias/$id"
            params={{ id: a.familiaId }}
            className="block px-4 py-3.5 active:bg-muted"
          >
            <span className="flex items-center justify-between gap-3">
              <span className="font-medium">{a.nomeFamilia}</span>
              <Pilula mapa={ASSINATURA} valor={a.status} />
            </span>
            <span className="mt-1 block text-sm text-muted-foreground">
              {a.planoNome} · próxima cobrança {data(a.proximaCobranca)}
              {a.ultimaCobranca
                ? ` · última ${COBRANCA[a.ultimaCobranca].rotulo.toLowerCase()}`
                : ""}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
