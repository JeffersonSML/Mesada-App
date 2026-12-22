import { createFileRoute } from "@tanstack/react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { toast } from "sonner";
import { ListTodo, Link2, Pencil, Plus, Search, Sparkles, Trash2, Unlink } from "lucide-react";
import { PageHeader } from "@/components/app/PageHeader";
import { ConfirmDialog, EmptyState, ErrorAlert, Field } from "@/components/app/common";
import { Button } from "@/components/ui/button";
import { StatusPill } from "@/components/app/kit";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { Switch } from "@/components/ui/switch";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  aderirTarefa,
  criarTarefa,
  desaderirTarefa,
  listarAderencias,
  editarTarefa,
  errMsg,
  formatBRL,
  formatDate,
  listarCategorias,
  listarFilhos,
  listarTarefas,
  parseNum,
  removerTarefa,
  sugerirValor,
  type ModoCalculo,
  type Natureza,
  type Provedor,
  type Tarefa,
  type TarefaInput,
  type TipoEvidencia,
  type TipoTarefa,
} from "@/lib/api";

export const Route = createFileRoute("/_app/tarefas")({
  head: () => ({
    meta: [
      { title: "Tarefas — MesadApp" },
      {
        name: "description",
        content: "Crie tarefas de bônus e obrigatórias e vincule-as a cada filho.",
      },
      { property: "og:title", content: "Tarefas — MesadApp" },
      {
        property: "og:description",
        content: "Crie tarefas de bônus e obrigatórias e vincule-as a cada filho.",
      },
    ],
  }),
  component: TarefasPage,
});

type FiltroNatureza = "todas" | Natureza;

function regrasDaTarefa(t: Tarefa) {
  return [
    t.tipo === "Avulsa"
      ? `Avulsa até ${t.validadeAvulsa ? formatDate(t.validadeAvulsa) : "—"}`
      : "Recorrente",
    t.requerAprovacao ? "Requer aprovação" : "Sem aprovação",
    t.permiteParcial ? "Aceita parcial" : null,
    t.tipoEvidencia === "Foto"
      ? "Foto como evidência"
      : t.tipoEvidencia === "IntegracaoAutomatica"
        ? t.provedorIntegracao
        : null,
  ].filter(Boolean) as string[];
}

function TarefasPage() {
  const qc = useQueryClient();
  const q = useQuery({ queryKey: ["tarefas"], queryFn: listarTarefas });
  const cats = useQuery({ queryKey: ["categorias"], queryFn: listarCategorias });
  const [edit, setEdit] = useState<Tarefa | "new" | null>(null);
  const [rm, setRm] = useState<Tarefa | null>(null);
  const [ader, setAder] = useState<Tarefa | null>(null);
  const [natureza, setNatureza] = useState<FiltroNatureza>("todas");
  const [categoria, setCategoria] = useState("todas");
  const [busca, setBusca] = useState("");
  const del = useMutation({
    mutationFn: (id: string) => removerTarefa(id),
    onSuccess: () => {
      toast.success("Tarefa removida.");
      setRm(null);
      qc.invalidateQueries({ queryKey: ["tarefas"] });
    },
    onError: (e) => toast.error(errMsg(e)),
  });
  const catNome = (id: string) => cats.data?.find((c) => c.id === id)?.nome ?? "Sem categoria";

  const todas = q.data ?? [];
  const visiveis = useMemo(() => {
    const termo = busca.trim().toLowerCase();
    return todas.filter(
      (t) =>
        (natureza === "todas" || t.natureza === natureza) &&
        (categoria === "todas" || t.categoriaId === categoria) &&
        (!termo ||
          t.nome.toLowerCase().includes(termo) ||
          (t.descricao ?? "").toLowerCase().includes(termo)),
    );
  }, [todas, natureza, categoria, busca]);
  const grupos = useMemo(() => {
    const m = new Map<string, Tarefa[]>();
    for (const t of visiveis)
      m.set(catNome(t.categoriaId), [...(m.get(catNome(t.categoriaId)) ?? []), t]);
    return [...m.entries()].sort(([a], [b]) => a.localeCompare(b, "pt-BR"));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [visiveis, cats.data]);
  const contagem = (n: FiltroNatureza) =>
    n === "todas" ? todas.length : todas.filter((t) => t.natureza === n).length;
  const filtrando = natureza !== "todas" || categoria !== "todas" || busca.trim() !== "";

  return (
    <>
      <PageHeader
        title="Tarefas"
        description="Defina as tarefas, como são recompensadas e quais filhos participam de cada uma."
        actions={
          <Button onClick={() => setEdit("new")}>
            <Plus className="size-4" /> Nova tarefa
          </Button>
        }
      />
      {q.isError && <ErrorAlert title="Não foi possível carregar as tarefas" error={q.error} />}
      {q.isPending ? (
        <div className="grid gap-3">
          {Array.from({ length: 4 }).map((_, i) => (
            <Skeleton key={i} className="h-16 rounded-xl" />
          ))}
        </div>
      ) : todas.length === 0 ? (
        <EmptyState
          icon={ListTodo}
          title="Nenhuma tarefa"
          text="Crie a primeira tarefa da família."
          action={
            <Button onClick={() => setEdit("new")}>
              <Plus className="size-4" /> Criar tarefa
            </Button>
          }
        />
      ) : (
        <>
          <div className="mb-4 flex flex-wrap items-center gap-3">
            <Tabs value={natureza} onValueChange={(v) => setNatureza(v as FiltroNatureza)}>
              <TabsList>
                {(["todas", "Bonus", "Obrigatoria"] as const).map((n) => (
                  <TabsTrigger key={n} value={n}>
                    {n === "todas" ? "Todas" : n === "Bonus" ? "Bônus" : "Obrigatórias"}
                    <span className="ml-1.5 tabular-nums text-muted-foreground">{contagem(n)}</span>
                  </TabsTrigger>
                ))}
              </TabsList>
            </Tabs>
            <Select value={categoria} onValueChange={setCategoria}>
              <SelectTrigger className="w-48" aria-label="Filtrar por categoria">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="todas">Todas as categorias</SelectItem>
                {(cats.data ?? []).map((c) => (
                  <SelectItem key={c.id} value={c.id}>
                    {c.nome}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <div className="relative min-w-48 flex-1 sm:max-w-xs">
              <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                value={busca}
                onChange={(e) => setBusca(e.target.value)}
                placeholder="Buscar tarefa"
                aria-label="Buscar tarefa"
                className="pl-9"
              />
            </div>
          </div>

          {visiveis.length === 0 ? (
            <div className="rounded-xl border bg-card px-6 py-12 text-center shadow-soft">
              <p className="font-medium">Nenhuma tarefa encontrada</p>
              <p className="mt-1 text-sm text-muted-foreground">Ajuste os filtros ou a busca.</p>
              {filtrando && (
                <Button
                  variant="outline"
                  size="sm"
                  className="mt-4"
                  onClick={() => {
                    setNatureza("todas");
                    setCategoria("todas");
                    setBusca("");
                  }}
                >
                  Limpar filtros
                </Button>
              )}
            </div>
          ) : (
            <section className="overflow-hidden rounded-xl border bg-card shadow-soft">
              {grupos.map(([nomeCategoria, itens]) => (
                <div key={nomeCategoria}>
                  <h2 className="border-b bg-muted/40 px-5 py-1.5 text-xs font-medium text-muted-foreground">
                    {nomeCategoria} <span className="tabular-nums">· {itens.length}</span>
                  </h2>
                  <ul className="divide-y border-b last:border-b-0">
                    {itens.map((t) => (
                      <li key={t.id} className="px-5 py-3.5">
                        <div className="flex flex-wrap items-start gap-x-4 gap-y-2">
                          <div className="min-w-0 flex-1 basis-52">
                            <div className="flex flex-wrap items-center gap-2">
                              <h3 className="font-medium">{t.nome}</h3>
                              {t.natureza === "Obrigatoria" ? (
                                <StatusPill tone="danger">
                                  Obrigatória
                                  {t.valorMulta ? ` · multa ${formatBRL(t.valorMulta)}` : ""}
                                </StatusPill>
                              ) : (
                                <StatusPill tone="info">Bônus</StatusPill>
                              )}
                            </div>
                            {t.descricao && (
                              <p className="mt-0.5 line-clamp-2 text-sm text-muted-foreground">
                                {t.descricao}
                              </p>
                            )}
                            <p className="mt-1 text-xs text-muted-foreground">
                              {regrasDaTarefa(t).join(" · ")}
                            </p>
                          </div>
                          <div className="font-semibold tabular-nums sm:text-right">
                            {t.modoCalculo === "ValorDireto"
                              ? formatBRL(t.valor ?? 0)
                              : `${t.pontos ?? 0} pts`}
                          </div>
                          <div className="flex w-full items-center justify-end gap-1 sm:w-auto">
                            <Button
                              size="sm"
                              variant="outline"
                              className="mr-auto h-11 sm:mr-0 sm:h-8"
                              aria-label={`Vincular filhos a ${t.nome}`}
                              onClick={() => setAder(t)}
                            >
                              <Link2 className="size-4" /> Filhos
                            </Button>
                            <Button
                              size="icon"
                              variant="ghost"
                              className="size-11 sm:size-9"
                              aria-label={`Editar ${t.nome}`}
                              onClick={() => setEdit(t)}
                            >
                              <Pencil className="size-4" />
                            </Button>
                            <Button
                              size="icon"
                              variant="ghost"
                              className="size-11 sm:size-9"
                              aria-label={`Remover ${t.nome}`}
                              onClick={() => setRm(t)}
                            >
                              <Trash2 className="size-4 text-destructive" />
                            </Button>
                          </div>
                        </div>
                      </li>
                    ))}
                  </ul>
                </div>
              ))}
            </section>
          )}
        </>
      )}
      {edit && <TarefaSheet tarefa={edit === "new" ? null : edit} onClose={() => setEdit(null)} />}
      {ader && <AderenciasDialog tarefa={ader} onClose={() => setAder(null)} />}
      <ConfirmDialog
        open={!!rm}
        onOpenChange={(o) => !o && setRm(null)}
        title="Remover tarefa?"
        description={`"${rm?.nome ?? ""}" deixará de estar disponível.`}
        confirmLabel="Remover"
        pending={del.isPending}
        onConfirm={() => rm && del.mutate(rm.id)}
      />
    </>
  );
}

function TarefaSheet({ tarefa, onClose }: { tarefa: Tarefa | null; onClose: () => void }) {
  const qc = useQueryClient();
  const cats = useQuery({ queryKey: ["categorias"], queryFn: listarCategorias });
  const filhos = useQuery({ queryKey: ["filhos"], queryFn: listarFilhos });
  const [f, setF] = useState({
    categoriaId: tarefa?.categoriaId ?? "",
    nome: tarefa?.nome ?? "",
    descricao: tarefa?.descricao ?? "",
    modoCalculo: (tarefa?.modoCalculo ?? "ValorDireto") as ModoCalculo,
    valor: tarefa?.valor != null ? String(tarefa.valor) : "",
    pontos: tarefa?.pontos != null ? String(tarefa.pontos) : "",
    permiteParcial: tarefa?.permiteParcial ?? false,
    tipo: (tarefa?.tipo ?? "Recorrente") as TipoTarefa,
    validadeAvulsa: tarefa?.validadeAvulsa?.slice(0, 10) ?? "",
    natureza: (tarefa?.natureza ?? "Bonus") as Natureza,
    valorMulta: tarefa?.valorMulta != null ? String(tarefa.valorMulta) : "",
    requerAprovacao: tarefa?.requerAprovacao ?? true,
    tipoEvidencia: (tarefa?.tipoEvidencia ?? "Nenhuma") as TipoEvidencia,
    provedorIntegracao: (tarefa?.provedorIntegracao ?? "") as Provedor | "",
  });
  const set = <K extends keyof typeof f>(k: K, v: (typeof f)[K]) => setF((s) => ({ ...s, [k]: v }));
  const [err, setErr] = useState<string | null>(null);
  const [sugFilho, setSugFilho] = useState("");

  const sug = useMutation({
    mutationFn: () => {
      if (!sugFilho) throw new Error("Escolha um filho para calcular a sugestão.");
      return sugerirValor(sugFilho, f.modoCalculo);
    },
    onSuccess: (r) => {
      if (r.modoCalculo === "Pontos") set("pontos", String(r.valor));
      else set("valor", String(r.valor));
      toast.success("Sugestão aplicada.");
    },
    onError: (e) => toast.error(errMsg(e)),
  });

  const save = useMutation({
    mutationFn: () => {
      if (!f.categoriaId) throw new Error("Escolha a categoria.");
      if (!f.nome.trim()) throw new Error("Informe o nome.");
      const valor = f.modoCalculo === "ValorDireto" ? parseNum(f.valor) : null;
      const pontos = f.modoCalculo === "Pontos" ? parseNum(f.pontos) : null;
      if (f.modoCalculo === "ValorDireto" && valor === null)
        throw new Error("Informe o valor da tarefa.");
      if (f.modoCalculo === "Pontos" && pontos === null)
        throw new Error("Informe os pontos da tarefa.");
      if (f.tipo === "Avulsa" && !f.validadeAvulsa)
        throw new Error("Informe a validade da tarefa avulsa.");
      if (f.tipoEvidencia === "IntegracaoAutomatica" && !f.provedorIntegracao)
        throw new Error("Escolha o provedor de integração.");
      const body: TarefaInput = {
        categoriaId: f.categoriaId,
        nome: f.nome.trim(),
        descricao: f.descricao.trim() || null,
        modoCalculo: f.modoCalculo,
        valor,
        pontos,
        permiteParcial: f.permiteParcial,
        tipo: f.tipo,
        validadeAvulsa: f.tipo === "Avulsa" ? f.validadeAvulsa : null,
        natureza: f.natureza,
        valorMulta: f.natureza === "Obrigatoria" ? parseNum(f.valorMulta) : null,
        requerAprovacao: f.requerAprovacao,
        tipoEvidencia: f.tipoEvidencia,
        provedorIntegracao:
          f.tipoEvidencia === "IntegracaoAutomatica" && f.provedorIntegracao
            ? f.provedorIntegracao
            : null,
      };
      return tarefa ? editarTarefa(tarefa.id, body) : criarTarefa(body);
    },
    onSuccess: () => {
      toast.success(tarefa ? "Tarefa atualizada." : "Tarefa criada.");
      qc.invalidateQueries({ queryKey: ["tarefas"] });
      onClose();
    },
    onError: (e) => setErr(errMsg(e)),
  });

  const Sel = <T extends string>({
    value,
    onChange,
    opts,
  }: {
    value: T | "";
    onChange: (v: T) => void;
    opts: [T, string][];
  }) => (
    <Select value={value} onValueChange={(v) => onChange(v as T)}>
      <SelectTrigger>
        <SelectValue placeholder="Selecione" />
      </SelectTrigger>
      <SelectContent>
        {opts.map(([v, l]) => (
          <SelectItem key={v} value={v}>
            {l}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
  const Toggle = ({
    id,
    label,
    checked,
    onChange,
  }: {
    id: string;
    label: string;
    checked: boolean;
    onChange: (b: boolean) => void;
  }) => (
    <div className="flex items-center justify-between rounded-lg border px-3 py-2">
      <Label htmlFor={id}>{label}</Label>
      <Switch id={id} checked={checked} onCheckedChange={onChange} />
    </div>
  );

  return (
    <Sheet open onOpenChange={(o) => !o && onClose()}>
      <SheetContent className="w-full overflow-y-auto sm:max-w-lg">
        <SheetHeader>
          <SheetTitle>{tarefa ? "Editar tarefa" : "Nova tarefa"}</SheetTitle>
          <SheetDescription>
            Os campos se ajustam às regras de cada tipo de tarefa.
          </SheetDescription>
        </SheetHeader>
        <form
          className="grid gap-4 px-4 pb-6 pt-2"
          onSubmit={(e) => {
            e.preventDefault();
            setErr(null);
            save.mutate();
          }}
        >
          <Field label="Categoria">
            <Sel
              value={f.categoriaId}
              onChange={(v) => set("categoriaId", v)}
              opts={(cats.data ?? []).map((c) => [c.id, c.nome])}
            />
          </Field>
          <Field label="Nome" htmlFor="t-nome">
            <Input id="t-nome" value={f.nome} onChange={(e) => set("nome", e.target.value)} />
          </Field>
          <Field label="Descrição" htmlFor="t-desc">
            <Textarea
              id="t-desc"
              value={f.descricao}
              onChange={(e) => set("descricao", e.target.value)}
            />
          </Field>

          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Modo de cálculo">
              <Sel
                value={f.modoCalculo}
                onChange={(v) => set("modoCalculo", v)}
                opts={[
                  ["ValorDireto", "Valor em R$"],
                  ["Pontos", "Pontos"],
                ]}
              />
            </Field>
            {f.modoCalculo === "ValorDireto" ? (
              <Field label="Valor (R$)" htmlFor="t-valor">
                <Input
                  id="t-valor"
                  inputMode="decimal"
                  value={f.valor}
                  onChange={(e) => set("valor", e.target.value)}
                />
              </Field>
            ) : (
              <Field label="Pontos" htmlFor="t-pontos">
                <Input
                  id="t-pontos"
                  inputMode="decimal"
                  value={f.pontos}
                  onChange={(e) => set("pontos", e.target.value)}
                />
              </Field>
            )}
          </div>
          <div className="flex flex-wrap items-end gap-2 rounded-lg border bg-muted/40 p-3">
            <div className="min-w-40 flex-1">
              <Field label="Sugerir com base na mesada de">
                <Sel
                  value={sugFilho}
                  onChange={setSugFilho}
                  opts={(filhos.data ?? []).map((x) => [x.id, x.nome])}
                />
              </Field>
            </div>
            <Button
              type="button"
              variant="outline"
              disabled={sug.isPending}
              onClick={() => sug.mutate()}
            >
              <Sparkles className="size-4" /> Sugerir valor
            </Button>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Tipo">
              <Sel
                value={f.tipo}
                onChange={(v) => set("tipo", v)}
                opts={[
                  ["Recorrente", "Recorrente"],
                  ["Avulsa", "Avulsa"],
                ]}
              />
            </Field>
            {f.tipo === "Avulsa" && (
              <Field label="Válida até" htmlFor="t-val">
                <Input
                  id="t-val"
                  type="date"
                  value={f.validadeAvulsa}
                  onChange={(e) => set("validadeAvulsa", e.target.value)}
                />
              </Field>
            )}
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Natureza">
              <Sel
                value={f.natureza}
                onChange={(v) => set("natureza", v)}
                opts={[
                  ["Bonus", "Bônus"],
                  ["Obrigatoria", "Obrigatória"],
                ]}
              />
            </Field>
            {f.natureza === "Obrigatoria" && (
              <Field label="Multa se não fizer (R$)" htmlFor="t-multa">
                <Input
                  id="t-multa"
                  inputMode="decimal"
                  value={f.valorMulta}
                  onChange={(e) => set("valorMulta", e.target.value)}
                />
              </Field>
            )}
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Evidência">
              <Sel
                value={f.tipoEvidencia}
                onChange={(v) => set("tipoEvidencia", v)}
                opts={[
                  ["Nenhuma", "Nenhuma"],
                  ["Foto", "Foto"],
                  ["IntegracaoAutomatica", "Integração automática"],
                ]}
              />
            </Field>
            {f.tipoEvidencia === "IntegracaoAutomatica" && (
              <Field label="Provedor">
                <Sel
                  value={f.provedorIntegracao}
                  onChange={(v) => set("provedorIntegracao", v)}
                  opts={[
                    ["Strava", "Strava"],
                    ["GoogleFit", "Google Fit"],
                    ["AppleHealth", "Apple Health"],
                  ]}
                />
              </Field>
            )}
          </div>
          <Toggle
            id="t-parcial"
            label="Aceita conclusão parcial"
            checked={f.permiteParcial}
            onChange={(b) => set("permiteParcial", b)}
          />
          <Toggle
            id="t-aprov"
            label="Requer aprovação do responsável"
            checked={f.requerAprovacao}
            onChange={(b) => set("requerAprovacao", b)}
          />

          {err && <p className="text-sm font-medium text-destructive">{err}</p>}
          <div className="flex justify-end gap-2">
            <Button type="button" variant="outline" onClick={onClose}>
              Cancelar
            </Button>
            <Button type="submit" disabled={save.isPending}>
              {save.isPending ? "Salvando…" : "Salvar"}
            </Button>
          </div>
        </form>
      </SheetContent>
    </Sheet>
  );
}

function AderenciasDialog({ tarefa, onClose }: { tarefa: Tarefa; onClose: () => void }) {
  const qc = useQueryClient();
  const filhos = useQuery({ queryKey: ["filhos"], queryFn: listarFilhos });
  const vinculos = useQuery({
    queryKey: ["aderencias", tarefa.id],
    queryFn: () => listarAderencias(tarefa.id),
  });
  const [override, setOverride] = useState<Record<string, string>>({});
  const porFilho = new Map((vinculos.data ?? []).map((a) => [a.usuarioComumId, a]));
  const m = useMutation({
    mutationFn: ({ uid, on }: { uid: string; on: boolean }) => {
      if (!on) return desaderirTarefa(tarefa.id, uid);
      const v = parseNum(override[uid] ?? "");
      return aderirTarefa(tarefa.id, {
        usuarioComumId: uid,
        valorOverride: tarefa.modoCalculo === "ValorDireto" ? v : null,
        pontosOverride: tarefa.modoCalculo === "Pontos" ? v : null,
      });
    },
    onSuccess: (_, v) => {
      toast.success(v.on ? "Filho vinculado à tarefa." : "Filho desvinculado.");
      qc.invalidateQueries({ queryKey: ["aderencias", tarefa.id] });
    },
    onError: (e: unknown, v) => {
      const s = (e as { status?: number }).status;
      toast.error(v.on && s === 400 ? "Este filho já está vinculado a esta tarefa." : errMsg(e));
      qc.invalidateQueries({ queryKey: ["aderencias", tarefa.id] });
    },
  });
  const unidade = tarefa.modoCalculo === "Pontos" ? "pts" : "R$";
  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Filhos em "{tarefa.nome}"</DialogTitle>
          <DialogDescription>
            Vincule ou desvincule filhos. Opcionalmente defina um{" "}
            {tarefa.modoCalculo === "Pontos" ? "número de pontos" : "valor"} diferente para cada um.
            Para mudar o valor de quem já está vinculado, desvincule e vincule de novo.
          </DialogDescription>
        </DialogHeader>
        {vinculos.isError && (
          <ErrorAlert title="Não foi possível ver quem já está vinculado" error={vinculos.error} />
        )}
        <div className="grid gap-2">
          {filhos.data?.map((x) => {
            const busy = m.isPending && m.variables?.uid === x.id;
            const v = porFilho.get(x.id);
            const ov = v
              ? tarefa.modoCalculo === "Pontos"
                ? v.pontosOverride
                : v.valorOverride
              : null;
            return (
              <div
                key={x.id}
                className="flex flex-wrap items-center gap-2 rounded-lg border px-3 py-2"
              >
                <span className="min-w-0 flex-1 basis-32 truncate font-semibold">{x.nome}</span>
                {v ? (
                  <>
                    <StatusPill tone="ok">Vinculado</StatusPill>
                    <span className="text-sm text-muted-foreground tabular-nums">
                      {ov != null
                        ? unidade === "R$"
                          ? formatBRL(ov)
                          : `${ov} pts`
                        : "valor da tarefa"}
                    </span>
                    <Button
                      aria-label={`Desvincular ${x.nome}`}
                      size="sm"
                      variant="outline"
                      disabled={busy}
                      onClick={() => m.mutate({ uid: x.id, on: false })}
                    >
                      <Unlink className="size-4" /> Desvincular
                    </Button>
                  </>
                ) : (
                  <>
                    <Input
                      className="w-24"
                      aria-label={`${tarefa.modoCalculo === "Pontos" ? "Pontos" : "Valor"} de ${x.nome}`}
                      placeholder={unidade}
                      inputMode="decimal"
                      value={override[x.id] ?? ""}
                      onChange={(e) => setOverride((s) => ({ ...s, [x.id]: e.target.value }))}
                    />
                    <Button
                      aria-label={`Vincular ${x.nome}`}
                      size="sm"
                      disabled={busy || vinculos.isPending}
                      onClick={() => m.mutate({ uid: x.id, on: true })}
                    >
                      <Link2 className="size-4" /> Vincular
                    </Button>
                  </>
                )}
              </div>
            );
          })}
          {filhos.data?.length === 0 && (
            <p className="text-sm text-muted-foreground">Nenhum filho cadastrado.</p>
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}
