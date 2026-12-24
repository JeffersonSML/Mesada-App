using Mesada.Application.Abstractions;
using Mesada.Application.Exceptions;
using Mesada.Application.Repositories;
using Mesada.Domain.Entities;
using Mesada.Domain.Enums;

namespace Mesada.Application.Execucoes;

/// <summary>
/// O filho anexa a foto de uma tarefa que pede evidência. Só vale enquanto a execução aguarda
/// aprovação (depois de decidida, a prova não muda), é dele, e a tarefa é do tipo Foto. O
/// tipo é conferido pelos primeiros bytes do arquivo, não pelo que o cliente declara.
/// </summary>
public sealed class EnviarEvidenciaUseCase(
    IExecucoesRepository execucoes,
    IEvidenciasRepository evidencias,
    IEvidenceStorageService storage,
    ITenantContextAccessor tenantContext,
    ITenantUnitOfWork unitOfWork)
{
    public const int TamanhoMaximoBytes = 5 * 1024 * 1024;
    public const int MaximoPorExecucao = 3;

    public async Task<Evidencia> ExecutarAsync(Guid execucaoId, Stream conteudo, CancellationToken ct = default)
    {
        var usuarioComumId = tenantContext.UsuarioComumId
            ?? throw new InvalidOperationException("Requisição sem usuário Comum autenticado.");

        var execucao = await execucoes.ObterPorIdAsync(execucaoId, ct)
            ?? throw new RecursoNaoEncontradoException("Execução não encontrada.");
        if (execucao.TarefaUsuario?.UsuarioComumId != usuarioComumId)
            throw new RecursoNaoEncontradoException("Execução não encontrada.");
        if (execucao.StatusAprovacao != StatusAprovacao.Pendente)
            throw new ValidacaoException("Esta execução não está aguardando aprovação; não dá mais para anexar foto.");
        if (execucao.TarefaUsuario.Tarefa?.TipoEvidencia != TipoEvidencia.Foto)
            throw new ValidacaoException("Esta tarefa não pede foto como evidência.");
        if (execucao.Evidencias.Count >= MaximoPorExecucao)
            throw new ValidacaoException($"Cada execução aceita no máximo {MaximoPorExecucao} fotos.");

        var bytes = await LerLimitadoAsync(conteudo, ct);
        var contentType = DetectarImagem(bytes)
            ?? throw new ValidacaoException("Envie uma imagem JPEG, PNG ou WebP.");

        using var memoria = new MemoryStream(bytes, writable: false);
        var storageKey = await storage.EnviarAsync(execucao.FamiliaId, execucao.Id, memoria, contentType, ct);

        var evidencia = new Evidencia
        {
            Id = Guid.NewGuid(),
            FamiliaId = execucao.FamiliaId,
            ExecucaoId = execucao.Id,
            Tipo = TipoEvidencia.Foto,
            StorageKey = storageKey,
        };
        evidencias.Adicionar(evidencia);
        await unitOfWork.SaveChangesAsync(ct);
        return evidencia;
    }

    private static async Task<byte[]> LerLimitadoAsync(Stream conteudo, CancellationToken ct)
    {
        using var destino = new MemoryStream();
        var buffer = new byte[81920];
        int lidos;
        while ((lidos = await conteudo.ReadAsync(buffer, ct)) > 0)
        {
            if (destino.Length + lidos > TamanhoMaximoBytes)
                throw new ValidacaoException("A foto passa de 5 MB. Envie uma imagem menor.");
            destino.Write(buffer, 0, lidos);
        }
        if (destino.Length == 0) throw new ValidacaoException("O arquivo está vazio.");
        return destino.ToArray();
    }

    internal static string? DetectarImagem(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A) return "image/png";
        if (b.Length >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return "image/webp";
        return null;
    }
}

public sealed record EvidenciaComUrl(Evidencia Evidencia, Uri Url);

/// <summary>O Master vê as fotos de uma execução por links temporários (10 min); o bucket nunca é público.</summary>
public sealed class ListarEvidenciasDaExecucaoUseCase(
    IExecucoesRepository execucoes, IEvidenciasRepository evidencias, IEvidenceStorageService storage)
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyList<EvidenciaComUrl>> ExecutarAsync(Guid execucaoId, CancellationToken ct = default)
    {
        _ = await execucoes.ObterPorIdAsync(execucaoId, ct) ?? throw new RecursoNaoEncontradoException("Execução não encontrada.");
        var lista = await evidencias.ListarPorExecucaoAsync(execucaoId, ct);
        var resultado = new List<EvidenciaComUrl>();
        foreach (var e in lista.Where(e => e.StorageKey is not null))
            resultado.Add(new EvidenciaComUrl(e, await storage.ObterUrlTemporariaAsync(e.StorageKey!, Validade, ct)));
        return resultado;
    }
}
