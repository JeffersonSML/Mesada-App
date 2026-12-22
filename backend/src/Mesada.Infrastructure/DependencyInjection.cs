using Amazon;
using Amazon.S3;
using Mesada.Application.Abstractions;
using Mesada.Application.Assinaturas;
using Mesada.Application.Auth;
using Mesada.Application.Administracao;
using Mesada.Application.Categorias;
using Mesada.Application.Ciclos;
using Mesada.Application.Convites;
using Mesada.Application.Execucoes;
using Mesada.Application.Familias;
using Mesada.Application.Notificacoes;
using Mesada.Application.Repositories;
using Mesada.Application.Suporte;
using Mesada.Application.Tarefas;
using Mesada.Infrastructure.Notifications;
using Mesada.Infrastructure.Payments;
using Mesada.Infrastructure.Persistence;
using Mesada.Infrastructure.Repositories;
using Mesada.Infrastructure.Security;
using Mesada.Infrastructure.Storage;
using Mesada.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using PagarMe;
using Resend;

namespace Mesada.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Requer que o chamador já tenha registrado um ITenantContextAccessor
    /// (em Mesada.Api, lendo os claims do JWT) antes de chamar este método —
    /// o TenantConnectionInterceptor do AppDbContext depende dele.
    /// </summary>
    private const string ChaveDataSourceApp = "mesada-app";
    private const string ChaveDataSourceAdmin = "mesada-admin";

    public static IServiceCollection AddMesadaInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // As NpgsqlDataSource são resolvidas lazily (primeira vez que algo
        // pede o serviço), nunca construídas aqui de forma eager: isso é o
        // que permite hosts de teste (WebApplicationFactory) sobrescreverem
        // ConnectionStrings via ConfigureAppConfiguration antes do primeiro
        // uso real — se lêssemos `configuration` diretamente neste método,
        // capturaríamos a configuração de ANTES desses overrides serem
        // aplicados.
        services.AddKeyedSingleton(ChaveDataSourceApp, (sp, _) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("MesadaApp")
                ?? throw new InvalidOperationException("ConnectionStrings:MesadaApp não configurada.");
            return new NpgsqlDataSourceBuilder(connectionString).MapMesadaEnums().Build();
        });

        services.AddKeyedSingleton(ChaveDataSourceAdmin, (sp, _) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("MesadaAdmin")
                ?? throw new InvalidOperationException("ConnectionStrings:MesadaAdmin não configurada.");
            return new NpgsqlDataSourceBuilder(connectionString).MapMesadaEnums().Build();
        });

        // Singleton (não Scoped): interceptor injetado via
        // AddInterceptors(sp.GetRequiredService<TenantConnectionInterceptor>())
        // entra na chave de cache do model/service-provider interno do EF
        // Core — uma instância nova por requisição fazia o EF Core enxergar
        // DbContextOptions "diferentes" a cada vez e reconstruir seu
        // container interno seguidamente, disparando
        // ManyServiceProvidersCreatedWarning por requisição (um interceptor
        // novo a cada resolução fazia o EF Core enxergar DbContextOptions
        // "diferentes" e reconstruir seu container interno seguidamente). Só
        // é seguro ser Singleton porque ITenantContextAccessor (ver
        // Program.cs) também é Singleton e não guarda estado por requisição.
        services.AddSingleton<TenantConnectionInterceptor>();

        // Mesmo com o interceptor fixo acima, o aviso ainda dispara na suíte
        // de testes de integração: cada uma das ~11 classes de teste sobe
        // seu próprio WebApplicationFactory (host + DI container isolados),
        // e cada host cria seu próprio NpgsqlDataSource/interceptor
        // Singleton — ou seja, muitos "internal service providers"
        // genuinamente distintos no mesmo processo de teste, cruzando o
        // limite de 20 do EF Core. Isso nunca acontece em produção (só existe
        // UM host real), então suprimir aqui é seguro — é exatamente o
        // cenário que a própria documentação do EF Core cita como
        // justificativa válida para ignorar este warning.
        services.AddDbContext<AppDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredKeyedService<NpgsqlDataSource>(ChaveDataSourceApp))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<TenantConnectionInterceptor>())
            .ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning)));

        services.AddDbContext<AdminDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredKeyedService<NpgsqlDataSource>(ChaveDataSourceAdmin))
            .UseSnakeCaseNamingConvention()
            .ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning)));

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SecaoConfiguracao));

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Repositórios do fluxo pré-tenant (login, resgate de convite) —
        // ver AdminUsuarioMasterRepository para a justificativa de usarem
        // AdminDbContext (mesada_admin) em vez de AppDbContext.
        services.AddScoped<IUsuarioMasterRepository, AdminUsuarioMasterRepository>();
        services.AddScoped<IUsuarioComumRepository, AdminUsuarioComumRepository>();
        services.AddScoped<IConviteAcessoRepository, AdminConviteAcessoRepository>();
        services.AddScoped<IFamiliaRepository, AdminFamiliaRepository>();
        services.AddMemoryCache();
        services.AddSingleton<IFamiliaAtivaChecker, FamiliaAtivaChecker>();
        services.AddScoped<IPainelAdminQuery, PainelAdminQuery>();
        services.AddScoped<ISuporteTicketsAdminRepository, AdminSuporteTicketsRepository>();
        services.AddScoped<ISuporteTicketsRepository, SuporteTicketsRepository>();
        services.AddScoped<PermissaoAdministradorService>();
        services.AddScoped<ObterMetricasAdminUseCase>();
        services.AddScoped<ListarFamiliasAdminUseCase>();
        services.AddScoped<ObterFamiliaAdminUseCase>();
        services.AddScoped<AlterarStatusFamiliaUseCase>();
        services.AddScoped<ListarPlanosAdminUseCase>();
        services.AddScoped<ListarAssinaturasAdminUseCase>();
        services.AddScoped<ListarTicketsAdminUseCase>();
        services.AddScoped<AtualizarStatusTicketAdminUseCase>();
        services.AddScoped<AbrirTicketSuporteUseCase>();
        services.AddScoped<ListarMeusTicketsSuporteUseCase>();
        services.AddScoped<IAdministradorRepository, AdminAdministradorRepository>();
        services.AddScoped<IGrupoAdministradorRepository, AdminGrupoAdministradorRepository>();
        services.AddScoped<IRedefinicaoSenhaRepository, AdminRedefinicaoSenhaRepository>();
        services.AddScoped<IUnitOfWork, AdminUnitOfWork>();

        // Consultas e repositórios tenant-scoped (AppDbContext / mesada_app / RLS).
        services.AddScoped<ITenantUnitOfWork, AppUnitOfWork>();
        services.AddScoped<IFilhosDaFamiliaQuery, FilhosDaFamiliaQuery>();
        services.AddScoped<IDestinatariosNotificacaoRepository, DestinatariosNotificacaoRepository>();
        services.AddScoped<IFilhosRepository, FilhosRepository>();
        services.AddScoped<IConvitesRepository, ConvitesRepository>();
        services.AddScoped<IMinhaFamiliaRepository, MinhaFamiliaRepository>();
        services.AddScoped<IMastersRepository, MastersRepository>();
        services.AddScoped<ICategoriasRepository, CategoriasRepository>();
        services.AddScoped<ITarefasRepository, TarefasRepository>();
        services.AddScoped<IAderenciasRepository, AderenciasRepository>();
        services.AddScoped<IExecucoesRepository, ExecucoesRepository>();
        services.AddScoped<IEvidenciasRepository, EvidenciasRepository>();
        services.AddScoped<EnviarEvidenciaUseCase>();
        services.AddScoped<ListarEvidenciasDaExecucaoUseCase>();
        services.AddScoped<ICiclosRepository, CiclosRepository>();

        services.AddScoped<AutenticarMasterUseCase>();
        services.AddScoped<ResgatarConviteComumUseCase>();
        services.AddScoped<ResgatarConviteMasterUseCase>();
        services.AddScoped<EsqueciSenhaMasterUseCase>();
        services.AddScoped<RedefinirSenhaMasterUseCase>();
        services.AddScoped<TrocarSenhaMasterUseCase>();
        services.AddScoped<CriarFamiliaUseCase>();
        services.AddScoped<ObterMinhaFamiliaUseCase>();
        services.AddScoped<AtualizarMinhaFamiliaUseCase>();
        services.AddScoped<ListarMastersUseCase>();
        services.AddScoped<DesativarMasterUseCase>();
        services.AddScoped<AutenticarAdministradorUseCase>();
        services.AddScoped<TrocarSenhaAdministradorUseCase>();
        services.AddScoped<AtualizarEmailProprioAdministradorUseCase>();
        services.AddScoped<ListarAdministradoresUseCase>();
        services.AddScoped<ConvidarAdministradorUseCase>();
        services.AddScoped<AtualizarAdministradorUseCase>();
        services.AddScoped<DesativarAdministradorUseCase>();
        services.AddScoped<ListarGruposAdministradorUseCase>();
        services.AddScoped<CriarGrupoAdministradorUseCase>();
        services.AddScoped<AtualizarGrupoAdministradorUseCase>();
        services.AddScoped<RemoverGrupoAdministradorUseCase>();
        services.AddScoped<ListarFilhosUseCase>();
        services.AddScoped<CriarFilhoUseCase>();
        services.AddScoped<AtualizarFilhoUseCase>();
        services.AddScoped<RemoverFilhoUseCase>();
        services.AddScoped<ListarConvitesUseCase>();
        services.AddScoped<CriarConviteUseCase>();
        services.AddScoped<RevogarConviteUseCase>();
        services.AddScoped<ListarCategoriasUseCase>();
        services.AddScoped<CriarCategoriaUseCase>();
        services.AddScoped<AtualizarCategoriaUseCase>();
        services.AddScoped<RemoverCategoriaUseCase>();
        services.AddScoped<ListarTarefasUseCase>();
        services.AddScoped<CriarTarefaUseCase>();
        services.AddScoped<AtualizarTarefaUseCase>();
        services.AddScoped<RemoverTarefaUseCase>();
        services.AddScoped<AdicionarAderenciaUseCase>();
        services.AddScoped<RemoverAderenciaUseCase>();
        services.AddScoped<ListarAderenciasDaTarefaUseCase>();
        services.AddScoped<SugerirValorTarefaUseCase>();
        services.AddScoped<MarcarExecucaoUseCase>();
        services.AddScoped<AprovarExecucaoUseCase>();
        services.AddScoped<RejeitarExecucaoUseCase>();
        services.AddScoped<ListarExecucoesPendentesUseCase>();
        services.AddScoped<ListarHistoricoExecucoesUseCase>();
        services.AddScoped<ListarMinhasTarefasUseCase>();
        services.AddScoped<FecharCicloUseCase>();
        services.AddScoped<ListarHistoricoCiclosUseCase>();
        services.AddScoped<ObterCicloAtualUseCase>();
        services.AddScoped<ListarDestinatariosNotificacaoUseCase>();
        services.AddScoped<AdicionarDestinatarioNotificacaoUseCase>();
        services.AddScoped<AtualizarDestinatarioNotificacaoUseCase>();
        services.AddScoped<RemoverDestinatarioNotificacaoUseCase>();

        services.AddInfraServicesExternas(configuration);

        return services;
    }

    /// <summary>
    /// Pagamento (Stone/Pagar.me), e-mail (Resend), push (FCM) e storage de
    /// evidências (S3-compatível) — Etapa 6. Cada registro constrói o
    /// cliente do SDK dentro de uma fábrica (AddSingleton(sp => ...)),
    /// nunca inline no corpo deste método: fábricas só executam no primeiro
    /// uso real, depois que toda configuração (inclusive overrides de
    /// teste) já foi aplicada — mesmo cuidado do NpgsqlDataSource acima.
    /// </summary>
    private static IServiceCollection AddInfraServicesExternas(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PagarMeOptions>(configuration.GetSection(PagarMeOptions.SecaoConfiguracao));
        services.AddSingleton<IPagarMeApiClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<PagarMeOptions>>().Value;
            return new PagarMeApiClient(options.SecretKey, null, null, null, null, null, null, null, false);
        });
        // Sem PagarMe:SecretKey o resto do app funciona e a contratação responde "pagamento não configurado".
        services.AddScoped<IPaymentProvider>(sp =>
            string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<PagarMeOptions>>().Value.SecretKey)
                ? new PagamentoNaoConfigurado()
                : ActivatorUtilities.CreateInstance<PagarMePaymentProvider>(sp));
        services.AddScoped<IAssinaturasRepository, AssinaturasRepository>();
        services.AddScoped<IAssinaturasWebhookRepository, AdminAssinaturasWebhookRepository>();
        services.AddScoped<ObterMinhaAssinaturaUseCase>();
        services.AddScoped<ContratarPlanoUseCase>();
        services.AddScoped<CancelarAssinaturaUseCase>();
        services.AddScoped<ProcessarWebhookPagarMeUseCase>();

        services.Configure<WebAppOptions>(configuration.GetSection(WebAppOptions.SecaoConfiguracao));
        services.AddSingleton<IAppUrlProvider, AppUrlProvider>();

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SecaoConfiguracao));
        // Sem chave do Resend o app continua de pé: e-mails viram um aviso no log (sem o corpo). A escolha é
        // feita ao resolver o serviço (não aqui) porque a configuração pode ser completada depois do registro.
        services.AddResend(_ => { });
        services.AddOptions<ResendClientOptions>().Configure<IConfiguration>((resendOptions, config) =>
        {
            resendOptions.ApiToken = config["Email:ResendApiKey"] ?? "";

            // Só usado para apontar a um servidor local/mock em testes — em
            // produção, deixar em branco e o SDK usa a API real do Resend.
            var apiUrlOverride = config["Email:ResendApiUrl"];
            if (!string.IsNullOrWhiteSpace(apiUrlOverride))
                resendOptions.ApiUrl = apiUrlOverride;
        });
        services.AddScoped<IEmailSender>(sp =>
            string.IsNullOrWhiteSpace(sp.GetRequiredService<IConfiguration>()["Email:ResendApiKey"])
                ? ActivatorUtilities.CreateInstance<LogOnlyEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<ResendEmailSender>(sp));
        services.AddScoped<IEmailDispatcher, EmailDispatcher>();
        services.AddScoped<INotificacaoConfigRepository, NotificacaoConfigRepository>();
        services.AddScoped<INotificadorFamilia, NotificadorFamilia>();
        services.AddScoped<ListarConfigEmailUseCase>();
        services.AddScoped<AtualizarConfigEmailUseCase>();

        services.Configure<FcmOptions>(configuration.GetSection(FcmOptions.SecaoConfiguracao));
        // Escolha lazy (na resolução), como o e-mail: sem service account o app funciona e o push vira aviso no log.
        services.AddScoped<IPushNotificationSender>(sp =>
            string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<FcmOptions>>().Value.CaminhoServiceAccount)
                ? ActivatorUtilities.CreateInstance<LogOnlyPushNotificationSender>(sp)
                : ActivatorUtilities.CreateInstance<FcmPushNotificationSender>(sp));
        services.AddScoped<IPushDispatcher, PushDispatcher>();
        services.AddScoped<IDispositivosPushRepository, DispositivosPushRepository>();
        services.AddScoped<IRegistroDispositivosPushRepository, AdminRegistroDispositivosPushRepository>();
        services.AddScoped<RegistrarDispositivoPushUseCase>();
        services.AddScoped<RemoverDispositivoPushUseCase>();
        services.AddScoped<ListarConfigPushUseCase>();
        services.AddScoped<AtualizarConfigPushUseCase>();

        services.Configure<S3Options>(configuration.GetSection(S3Options.SecaoConfiguracao));
        services.AddSingleton<IAmazonS3>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<S3Options>>().Value;
            var credenciais = new Amazon.Runtime.BasicAWSCredentials(options.AccessKey, options.SecretKey);
            // SignatureVersion = "4": afeta a assinatura das chamadas
            // autenticadas normais (PutObject etc.). Testando localmente
            // (ver S3EvidenceStorageServiceTests) descobri que isso NÃO
            // muda o esquema de GetPreSignedURLAsync quando ServiceUrl é
            // customizado sem RegionEndpoint — a URL pré-assinada continua
            // saindo em V2 (AWSAccessKeyId/Signature) nesta versão do SDK.
            // Se o provedor S3-compatível escolhido exigir V4 também nas
            // URLs pré-assinadas, revisitar com a documentação dele em mãos.
            var config = string.IsNullOrWhiteSpace(options.ServiceUrl)
                ? new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region), SignatureVersion = "4" }
                : new AmazonS3Config { ServiceURL = options.ServiceUrl, ForcePathStyle = true, SignatureVersion = "4" };
            return new AmazonS3Client(credenciais, config);
        });
        services.AddScoped<IEvidenceStorageService, S3EvidenceStorageService>();

        return services;
    }
}
