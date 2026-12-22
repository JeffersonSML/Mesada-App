namespace Mesada.Application.Notificacoes;

/// <summary>Texto de push é curto e aparece na tela bloqueada: sem valores em dinheiro, só o que a pessoa precisa para abrir o app.</summary>
public static class PushTemplates
{
    public static (string Titulo, string Corpo) AprovacaoNecessaria(string nomeFilho, string nomeTarefa) =>
        ("Tarefa aguardando aprovação", $"{nomeFilho} marcou \"{nomeTarefa}\" como feita.");

    public static (string Titulo, string Corpo) TarefaAprovada(string nomeTarefa) =>
        ("Tarefa aprovada", $"\"{nomeTarefa}\" foi aprovada. Muito bem!");

    public static (string Titulo, string Corpo) TarefaRejeitada(string nomeTarefa) =>
        ("Tarefa não aprovada", $"\"{nomeTarefa}\" não foi aprovada desta vez. Fale com seu responsável.");

    public static (string Titulo, string Corpo) MesadaFechadaParaMaster(string nomeFilho) =>
        ("Mesada fechada", $"O ciclo de {nomeFilho} foi fechado.");

    public static (string Titulo, string Corpo) MesadaFechadaParaFilho() =>
        ("Sua mesada foi fechada", "Abra o app para ver o resumo do período.");
}
