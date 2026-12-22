---
name: MesadApp (painel do responsável)
description: Painel financeiro claro e sóbrio para quem decide a mesada da família.
colors:
  ink-navy: "oklch(0.27 0.06 255)"
  canvas: "oklch(0.977 0.006 250)"
  surface: "oklch(1 0 0)"
  line: "oklch(0.925 0.008 250)"
  muted-ink: "oklch(0.5 0.035 250)"
  indigo-action: "oklch(0.54 0.23 277)"
  indigo-soft: "oklch(0.955 0.03 277)"
  debt-red: "oklch(0.54 0.2 25)"
  balance-green: "oklch(0.52 0.13 155)"
  warn-amber: "oklch(0.72 0.15 65)"
typography:
  page-title:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.875rem"
    fontWeight: 700
    letterSpacing: "-0.025em"
  panel-title:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "1rem"
    fontWeight: 600
    letterSpacing: "-0.025em"
  figure:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.875rem"
    fontWeight: 700
    fontFeature: "tnum"
  body:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 400
rounded:
  md: "8px"
  lg: "10px"
  xl: "14px"
  full: "9999px"
spacing:
  panel-x: "20px"
  row-y: "14px"
  gap: "24px"
components:
  panel:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.xl}"
  button-primary:
    backgroundColor: "{colors.indigo-action}"
    textColor: "{colors.surface}"
    rounded: "{rounded.full}"
  status-pill:
    backgroundColor: "{colors.indigo-soft}"
    textColor: "{colors.ink-navy}"
    rounded: "{rounded.full}"
---

# Design System: MesadApp (painel do responsável)

## Overview

Painel financeiro claro para o responsável (perfil Master). Primeiro o que depende dele (aprovar), depois quanto cada filho recebe no ciclo e quem está com dívida. Referência de acabamento: painéis financeiros de produto bem executados. Escolha do usuário: a saída padrão da categoria, sem mundo temático. Só o nome MesadApp é compromisso de marca; o monograma "M" é provisório.

## Colors

- **Tinta azul-marinho** (`ink-navy`) para texto e números; **canvas** azul-acinzentado muito claro; **surface** branca para painéis.
- **Índigo** (`indigo-action`) só para ação, seleção e links. Nunca decoração.
- **Vermelho** só para dívida; **verde** só para saldo ok; **âmbar** para execução parcial.
- Modo escuro: mesma lógica sobre fundo azul-marinho profundo; índigo mais claro com texto escuro.

### Named Rules

- Cor com função: se não indica ação, estado ou dívida, fica neutra.
- Um cartão âncora por tela, nunca cartões dentro de cartões.

## Typography

Inter em tudo (fonte de trabalho; um só rosto). Escala curta: título de página 30px/700, título de painel 16px/600, corpo 14px, apoio 12px. Valores monetários em algarismos tabulares. Sem caixa alta espaçada acima de títulos.

## Layout

Menu lateral fixo claro (mantido por escolha do usuário) e área de conteúdo até 72rem. Dashboard: coluna principal de aprovações (1.7fr) e coluna lateral de resumo (1fr); tabela de filhos em largura total. Abaixo de `sm` a tabela vira lista de linhas com pares rótulo/valor. Colapso estrutural, não tipografia fluida.

## Elevation & Depth

Sombra de duas camadas, muito sutil, mais borda de 1px (`line`). Sem halos, sem vidro.

## Shapes

Painéis com raio 14px; controles 8–10px; botões primários e pílulas de status totalmente arredondados.

## Components

- **Painel**: título 16px/600, ação ou resumo à direita, conteúdo separado por linhas finas.
- **Linha de aprovação**: pílula de status, data, valor tabular, Rejeitar (contorno) e Aprovar (índigo).
- **Tabela de filhos**: avatar com inicial, período do ciclo, Base, Bônus, Multas, Previsto (negrito) e Dívida.
- **Estados**: esqueleto de carregamento, vazio explicativo ("Tudo em dia"), erro em alerta.

## Do's and Don'ts

- Faça: mostrar só dados que a API devolve; explicar vazios em vez de preencher.
- Faça: manter números tabulares e alinhados à direita.
- Não: gamificação infantil (estrelas, confete, mascotes).
- Não: cartão grande só com um número quando a lista que o explica cabe ao lado.
- Não: laranja sobre escuro como identidade (era o visual anterior).
