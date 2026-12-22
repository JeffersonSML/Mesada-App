import { useQuery } from "@tanstack/react-query";
import { findMe, listarAdmins, listarGrupos } from "@/lib/admin-api";

/** Descobre o administrador logado e se ele pertence ao grupo Owner. */
export function useAdminMe() {
  const admins = useQuery({ queryKey: ["admin", "administradores"], queryFn: listarAdmins });
  const grupos = useQuery({ queryKey: ["admin", "grupos"], queryFn: listarGrupos });
  const me = admins.data ? findMe(admins.data) : undefined;
  const grupo = grupos.data?.find((g) => g.id === me?.grupoId);
  const isOwner = !!me && (me.grupoNome === "Owner" || (grupo?.sistema ?? false));
  /** Owner tem todas as áreas; os demais, só as chaves ligadas no grupo (o backend confere de novo em cada rota). */
  const pode = (chave: string) => isOwner || grupo?.permissoes?.[chave] === true;
  return { me, isOwner, pode, loading: admins.isPending || grupos.isPending };
}
