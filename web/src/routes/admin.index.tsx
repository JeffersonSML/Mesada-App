import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { useEffect } from "react";
import { useAdminMe } from "@/components/admin/useAdminMe";
import { getAdminToken } from "@/lib/admin-api";

export const Route = createFileRoute("/admin/")({
  ssr: false,
  component: AdminIndex,
});

/** Entrada do painel: leva cada administrador à primeira área que o grupo dele libera. */
function AdminIndex() {
  const navigate = useNavigate();
  const { loading, pode } = useAdminMe();
  const logado = !!getAdminToken();
  useEffect(() => {
    if (!logado) {
      navigate({ to: "/admin/login", replace: true });
      return;
    }
    if (loading) return;
    const destino = pode("metricas")
      ? "/admin/metricas"
      : pode("familias")
        ? "/admin/familias"
        : pode("assinaturas")
          ? "/admin/assinaturas"
          : pode("suporte")
            ? "/admin/suporte"
            : "/admin/perfil";
    navigate({ to: destino, replace: true });
  }, [loading, logado, pode, navigate]);
  return <div className="min-h-screen bg-background" />;
}
