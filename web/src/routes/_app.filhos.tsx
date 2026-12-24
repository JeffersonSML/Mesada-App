import { createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { toast } from "sonner";
import { Pencil, Plus, RefreshCw, Trash2, Users } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ConfirmDialog, EmptyState, ErrorAlert, Field } from "@/components/app/common";
import { ChildAvatar, Panel, StatusPill } from "@/components/app/kit";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  CICLOS,
  criarFilho,
  editarFilho,
  errMsg,
  formatBRL,
  listarFilhos,
  parseNum,
  removerFilho,
  type Ciclo,
  type Filho,
} from "@/lib/api";
import { cn } from "@/lib/utils";

export const Route = createFileRoute("/_app/filhos")({
  head: () => ({
    meta: [
      { title: "Gestão de Filhos — MesadApp" },
      {
        name: "description",
        content: "Cadastre, edite e acompanhe o saldo devedor de cada filho.",
      },
      { property: "og:title", content: "Gestão de Filhos — MesadApp" },
      {
        property: "og:description",
        content: "Cadastre, edite e acompanhe o saldo devedor de cada filho.",
      },
    ],
  }),
  component: FilhosPage,
});

function FilhosPage() {
  const qc = useQueryClient();
  const { data, isPending, isError, error, refetch, isFetching } = useQuery({
    queryKey: ["filhos"],
    queryFn: listarFilhos,
  });
  const [editing, setEditing] = useState<Filho | "new" | null>(null);
  const [removing, setRemoving] = useState<Filho | null>(null);

  const rm = useMutation({
    mutationFn: (id: string) => removerFilho(id),
    onSuccess: () => {
      toast.success("Filho removido.");
      setRemoving(null);
      qc.invalidateQueries({ queryKey: ["filhos"] });
      qc.invalidateQueries({ queryKey: ["ciclo-atual"] });
    },
    onError: (e) => toast.error(errMsg(e)),
  });

  const comDivida = data?.filter((f) => f.saldoDevedorAcumulado > 0).length ?? 0;

  return (
    <>
      <PageHeader
        title="Gestão de Filhos"
        description="Cadastre os filhos da família, defina a mesada base e acompanhe o saldo devedor de cada um."
        actions={
          <>
            <Button variant="outline" onClick={() => refetch()} disabled={isFetching}>
              <RefreshCw className={cn("size-4", isFetching && "animate-spin")} />
              Atualizar
            </Button>
            <Button onClick={() => setEditing("new")}>
              <Plus className="size-4" /> Novo filho
            </Button>
          </>
        }
      />

      {isError && <ErrorAlert title="Não foi possível carregar os filhos" error={error} />}

      {isPending ? (
        <div className="grid gap-3">
          {Array.from({ length: 3 }).map((_, i) => (
            <Skeleton key={i} className="h-16 rounded-xl" />
          ))}
        </div>
      ) : data && data.length === 0 ? (
        <EmptyState
          icon={Users}
          title="Nenhum filho cadastrado ainda"
          text="Cadastre o primeiro filho para começar a montar a mesada e as tarefas."
          action={
            <Button onClick={() => setEditing("new")}>
              <Plus className="size-4" /> Cadastrar filho
            </Button>
          }
        />
      ) : data ? (
        <Panel
          title={`${data.length} ${data.length === 1 ? "filho" : "filhos"}`}
          aside={
            <span
              className={cn(
                "text-sm",
                comDivida > 0 ? "font-medium text-destructive" : "text-muted-foreground",
              )}
            >
              {comDivida > 0 ? `${comDivida} com saldo devedor` : "Ninguém com saldo devedor"}
            </span>
          }
        >
          <div
            aria-hidden="true"
            className={cn(
              LINHA_GRID,
              "hidden border-t py-2 text-xs font-medium text-muted-foreground md:grid",
            )}
          >
            <span>Filho</span>
            <span>Ciclo</span>
            <span className="text-right">Mesada base</span>
            <span className="text-right">Valor do ponto</span>
            <span>Situação</span>
            <span className="w-20" />
          </div>
          <ul className="divide-y border-t">
            {data.map((f) => {
              const devedor = f.saldoDevedorAcumulado > 0;
              const nome = f.apelido || f.nome;
              return (
                <li key={f.id} className={cn(LINHA_GRID, "relative items-center py-3.5")}>
                  <div className="col-span-2 flex min-w-0 items-center gap-3 pr-24 md:col-span-1 md:pr-0">
                    <ChildAvatar name={nome} />
                    <div className="min-w-0">
                      <div className="truncate font-medium">{f.nome}</div>
                      <div className="truncate text-xs text-muted-foreground">
                        {f.apelido ? `Apelido: ${f.apelido}` : "Sem apelido"}
                      </div>
                    </div>
                  </div>
                  <Dado rotulo="Ciclo" className="md:justify-start">
                    {f.cicloFechamento}
                  </Dado>
                  <Dado rotulo="Mesada base" className="font-medium tabular-nums md:justify-end">
                    {formatBRL(f.mesadaBase)}
                  </Dado>
                  <Dado rotulo="Valor do ponto" className="tabular-nums md:justify-end">
                    {f.valorPonto != null ? (
                      formatBRL(f.valorPonto)
                    ) : (
                      <span className="text-muted-foreground">—</span>
                    )}
                  </Dado>
                  <Dado rotulo="Situação" className="md:justify-start">
                    {devedor ? (
                      <span className="flex flex-col">
                        <StatusPill tone="danger" className="w-fit">
                          Em dívida
                        </StatusPill>
                        <span className="mt-0.5 text-xs font-medium tabular-nums text-destructive">
                          {formatBRL(f.saldoDevedorAcumulado)}
                        </span>
                      </span>
                    ) : (
                      <StatusPill tone="ok">Em dia</StatusPill>
                    )}
                  </Dado>
                  <div className="absolute right-2 top-1.5 flex justify-end gap-1 md:static md:w-20">
                    <Button
                      size="icon"
                      variant="ghost"
                      className="size-11 md:size-9"
                      aria-label={`Editar ${f.nome}`}
                      onClick={() => setEditing(f)}
                    >
                      <Pencil className="size-4" />
                    </Button>
                    <Button
                      size="icon"
                      variant="ghost"
                      className="size-11 md:size-9"
                      aria-label={`Remover ${f.nome}`}
                      onClick={() => setRemoving(f)}
                    >
                      <Trash2 className="size-4 text-destructive" />
                    </Button>
                  </div>
                </li>
              );
            })}
          </ul>
        </Panel>
      ) : null}

      {editing && (
        <FilhoDialog filho={editing === "new" ? null : editing} onClose={() => setEditing(null)} />
      )}
      <ConfirmDialog
        open={!!removing}
        onOpenChange={(o) => !o && setRemoving(null)}
        title="Remover filho?"
        description={`${removing?.nome ?? ""} deixará de aparecer no painel. O histórico é preservado.`}
        confirmLabel="Remover"
        pending={rm.isPending}
        onConfirm={() => removing && rm.mutate(removing.id)}
      />
    </>
  );
}

/** Colunas da lista: no celular, nome + ação em cima e os dados em pares embaixo. */
const LINHA_GRID =
  "grid grid-cols-2 gap-x-4 gap-y-3 px-5 md:grid-cols-[minmax(0,2fr)_1fr_1fr_1fr_1fr_auto]";

function Dado({
  rotulo,
  children,
  className,
}: {
  rotulo: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <div className={cn("flex flex-col gap-0.5 text-sm md:flex-row md:items-center", className)}>
      <span className="text-xs text-muted-foreground md:hidden">{rotulo}</span>
      <span>{children}</span>
    </div>
  );
}

function FilhoDialog({ filho, onClose }: { filho: Filho | null; onClose: () => void }) {
  const qc = useQueryClient();
  const [nome, setNome] = useState(filho?.nome ?? "");
  const [apelido, setApelido] = useState(filho?.apelido ?? "");
  const [ciclo, setCiclo] = useState<Ciclo>(filho?.cicloFechamento ?? "Mensal");
  const [mesada, setMesada] = useState(filho?.mesadaBase != null ? String(filho.mesadaBase) : "");
  const [ponto, setPonto] = useState(filho?.valorPonto != null ? String(filho.valorPonto) : "");
  const [err, setErr] = useState<string | null>(null);

  const save = useMutation({
    mutationFn: () => {
      const mesadaBase = parseNum(mesada);
      const valorPonto = parseNum(ponto);
      if (!nome.trim()) throw new Error("Informe o nome.");
      if (mesadaBase === null || mesadaBase < 0)
        throw new Error("Mesada base deve ser um valor ≥ 0.");
      if (valorPonto !== null && valorPonto <= 0)
        throw new Error("Valor do ponto deve ser maior que zero.");
      const body = {
        nome: nome.trim(),
        apelido: apelido.trim() || null,
        cicloFechamento: ciclo,
        mesadaBase,
        valorPonto,
      };
      return filho ? editarFilho(filho.id, body) : criarFilho(body);
    },
    onSuccess: () => {
      toast.success(filho ? "Filho atualizado." : "Filho cadastrado.");
      qc.invalidateQueries({ queryKey: ["filhos"] });
      onClose();
    },
    onError: (e) => setErr(errMsg(e)),
  });

  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{filho ? "Editar filho" : "Novo filho"}</DialogTitle>
          <DialogDescription>Dados usados para calcular a mesada.</DialogDescription>
        </DialogHeader>
        <form
          className="grid gap-4"
          onSubmit={(e) => {
            e.preventDefault();
            setErr(null);
            save.mutate();
          }}
        >
          <Field label="Nome" htmlFor="f-nome">
            <Input id="f-nome" value={nome} onChange={(e) => setNome(e.target.value)} />
          </Field>
          <Field label="Apelido (opcional)" htmlFor="f-apelido">
            <Input id="f-apelido" value={apelido} onChange={(e) => setApelido(e.target.value)} />
          </Field>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Ciclo de fechamento">
              <Select value={ciclo} onValueChange={(v) => setCiclo(v as Ciclo)}>
                <SelectTrigger>
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {CICLOS.map((c) => (
                    <SelectItem key={c} value={c}>
                      {c}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </Field>
            <Field label="Mesada base (R$)" htmlFor="f-mesada">
              <Input
                id="f-mesada"
                inputMode="decimal"
                value={mesada}
                onChange={(e) => setMesada(e.target.value)}
              />
            </Field>
            <Field label="Valor do ponto (R$)" htmlFor="f-ponto" hint="Só para tarefas em pontos.">
              <Input
                id="f-ponto"
                inputMode="decimal"
                value={ponto}
                onChange={(e) => setPonto(e.target.value)}
              />
            </Field>
          </div>
          {err && <p className="text-sm font-medium text-destructive">{err}</p>}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose}>
              Cancelar
            </Button>
            <Button type="submit" disabled={save.isPending}>
              {save.isPending ? "Salvando…" : "Salvar"}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
