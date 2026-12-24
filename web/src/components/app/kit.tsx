import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

/** Inicial do filho em círculo neutro-índigo. Cor única de propósito: não há “cor por filho” até a API oferecer uma. */
export function ChildAvatar({ name, className }: { name: string; className?: string }) {
  const initial = name.trim().charAt(0).toUpperCase() || "?";
  return (
    <span
      aria-hidden="true"
      className={cn(
        "grid size-9 shrink-0 place-items-center rounded-full bg-primary-soft text-sm font-semibold text-accent-foreground",
        className,
      )}
    >
      {initial}
    </span>
  );
}

const PILL_TONE = {
  neutral: "bg-secondary text-secondary-foreground",
  info: "bg-primary-soft text-accent-foreground",
  ok: "bg-success-soft text-success",
  warn: "bg-warning-soft text-warning-foreground dark:text-warning",
  danger: "bg-destructive-soft text-destructive",
} as const;

export function StatusPill({
  tone = "neutral",
  children,
  className,
}: {
  tone?: keyof typeof PILL_TONE;
  children: ReactNode;
  className?: string;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-medium",
        PILL_TONE[tone],
        className,
      )}
    >
      {children}
    </span>
  );
}

/** Cartão de painel: um nível só, sem cartões aninhados. */
export function Panel({
  title,
  aside,
  children,
  className,
}: {
  title: string;
  aside?: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  return (
    <section className={cn("rounded-xl border bg-card shadow-soft", className)}>
      <header className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 px-5 pb-3 pt-4">
        <h2 className="text-base font-semibold tracking-tight">{title}</h2>
        {aside}
      </header>
      {children}
    </section>
  );
}
