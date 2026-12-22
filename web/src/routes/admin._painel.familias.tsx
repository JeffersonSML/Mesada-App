import { Link, Outlet, createFileRoute, useMatches } from "@tanstack/react-router";
import { useQuery } from "@tanstack/react-query";
import { useDeferredValue, useState } from "react";
import { Home, Search } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { EmptyState } from "@/components/app/common";
import { Input } from "@/components/ui/input";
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
import { ErroPainel, FAMILIA, Pilula, ASSINATURA } from "@/components/admin/painel";
import { familiasAdmin, type FamiliaAdminItem, type StatusFamilia } from "@/lib/admin-api";
import { formatBRL, formatDate } from "@/lib/api";

export const Route = createFileRoute("/admin/_painel/familias")({
  head: () => ({
    meta: [
      { title: "Famílias — Administração MesadApp" },
      {
        name: "description",
        content: "Todas as famílias cadastradas, com plano, situação e tamanho.",
      },
      { name: "robots", content: "noindex" },
    ],
  }),
  component: FamiliasLayout,
});

/** A lista e o detalhe compartilham o caminho; o detalhe (filha) substitui a lista. */
function FamiliasLayout() {
  const matches = useMatches();
  const emDetalhe = matches.some((m) => m.routeId === "/admin/_painel/familias/$id");
  return emDetalhe ? <Outlet /> : <Lista />;
}

const FILTROS: { valor: "todas" | StatusFamilia; rotulo: string }[] = [
  { valor: "todas", rotulo: "Todas" },
  { valor: "Ativa", rotulo: "Ativas" },
  { valor: "Suspensa", rotulo: "Suspensas" },
];

function Lista() {
  const [busca, setBusca] = useState("");
  const [filtro, setFiltro] = useState<"todas" | StatusFamilia>("todas");
  const termo = useDeferredValue(busca.trim());
  const q = useQuery({
    queryKey: ["admin", "familias", termo, filtro],
    queryFn: () =>
      familiasAdmin({
        ...(termo ? { busca: termo } : {}),
        ...(filtro !== "todas" ? { status: filtro } : {}),
      }),
    placeholderData: (prev) => prev,
  });

  return (
    <div>
      <PageHeader
        title="Famílias"
        description="Quem usa o MesadApp. Abra uma família para ver responsáveis, filhos, cobranças e tickets."
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="relative w-full sm:max-w-sm">
          <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            value={busca}
            onChange={(e) => setBusca(e.target.value)}
            placeholder="Buscar pelo nome da família"
            aria-label="Buscar família pelo nome"
            className="pl-9"
          />
        </div>
        <Tabs value={filtro} onValueChange={(v) => setFiltro(v as typeof filtro)}>
          <TabsList aria-label="Situação">
            {FILTROS.map((f) => (
              <TabsTrigger key={f.valor} value={f.valor}>
                {f.rotulo}
              </TabsTrigger>
            ))}
          </TabsList>
        </Tabs>
      </div>

      {q.isPending && <Skeleton className="h-64 w-full rounded-xl" />}
      {q.isError && <ErroPainel title="Não foi possível carregar as famílias" error={q.error} />}
      {q.data &&
        (q.data.length === 0 ? (
          <EmptyState
            icon={Home}
            title={
              termo || filtro !== "todas" ? "Nenhuma família encontrada" : "Ainda não há famílias"
            }
            text={
              termo || filtro !== "todas"
                ? "Mude a busca ou o filtro de situação."
                : "Quando alguém se cadastrar, a família aparece aqui."
            }
          />
        ) : (
          <>
            <Tabela itens={q.data} />
            <Cartoes itens={q.data} />
          </>
        ))}
    </div>
  );
}

function Plano({ f }: { f: FamiliaAdminItem }) {
  if (!f.assinatura) return <span className="text-muted-foreground">Sem assinatura</span>;
  return (
    <span className="flex flex-wrap items-center gap-2">
      <span>{f.assinatura.planoNome}</span>
      <Pilula mapa={ASSINATURA} valor={f.assinatura.status} />
    </span>
  );
}

function Tabela({ itens }: { itens: FamiliaAdminItem[] }) {
  return (
    <div className="hidden overflow-hidden rounded-xl border bg-card shadow-soft md:block">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="pl-5">Família</TableHead>
            <TableHead>Situação</TableHead>
            <TableHead>Plano</TableHead>
            <TableHead className="text-right">Responsáveis</TableHead>
            <TableHead className="text-right">Filhos</TableHead>
            <TableHead className="pr-5 text-right">Desde</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {itens.map((f) => (
            <TableRow key={f.id}>
              <TableCell className="pl-5 font-medium">
                <Link
                  to="/admin/familias/$id"
                  params={{ id: f.id }}
                  className="hover:underline focus-visible:underline"
                >
                  {f.nome}
                </Link>
              </TableCell>
              <TableCell>
                <Pilula mapa={FAMILIA} valor={f.status} />
              </TableCell>
              <TableCell>
                <Plano f={f} />
              </TableCell>
              <TableCell className="text-right tabular-nums">{f.masters}</TableCell>
              <TableCell className="text-right tabular-nums">{f.filhos}</TableCell>
              <TableCell className="pr-5 text-right tabular-nums text-muted-foreground">
                {formatDate(f.criadaEm)}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

function Cartoes({ itens }: { itens: FamiliaAdminItem[] }) {
  return (
    <ul className="divide-y rounded-xl border bg-card shadow-soft md:hidden">
      {itens.map((f) => (
        <li key={f.id}>
          <Link
            to="/admin/familias/$id"
            params={{ id: f.id }}
            className="block px-4 py-3.5 active:bg-muted"
          >
            <span className="flex items-center justify-between gap-3">
              <span className="font-medium">{f.nome}</span>
              <Pilula mapa={FAMILIA} valor={f.status} />
            </span>
            <span className="mt-1 block text-sm text-muted-foreground">
              {f.assinatura
                ? `${f.assinatura.planoNome} · ${f.assinatura.precoMensal > 0 ? formatBRL(f.assinatura.precoMensal) : "grátis"}`
                : "Sem assinatura"}
              {" · "}
              {f.masters} resp. · {f.filhos} {f.filhos === 1 ? "filho" : "filhos"}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
