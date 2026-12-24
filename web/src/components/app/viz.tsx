import { BarChart3, Table2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { cn } from "@/lib/utils";

export function AlternarTabela({ ativo, onClick }: { ativo: boolean; onClick: () => void }) {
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

export function Tabela({ colunas, linhas }: { colunas: string[]; linhas: string[][] }) {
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
