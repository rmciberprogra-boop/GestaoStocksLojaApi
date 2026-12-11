using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using GestaoStocksLojaApi.BackgroundJobs;
using GestaoStocksLojaApi.Data;
using GestaoStocksLojaApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Configurar ligação ao PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Ligação 'DefaultConnection' não configurada.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Registar serviços de regras de negócio, autenticação JWT e job em background (48h)
builder.Services.AddScoped<EncomendaService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddHostedService<ExpiracaoEncomendasWorker>();

// Configurar autenticação JWT Bearer e políticas de acesso da equipa
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Chave 'Jwt:Key' não configurada.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "GestaoStocksLojaApi",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "GestaoStocksLojaClientes",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("EquipaLoja", policy => policy.RequireRole("Admin", "Funcionaria"))
    .AddPolicy("ApenasAdmin", policy => policy.RequireRole("Admin"));

// Limitar taxa de pedidos para evitar abuso de reservas/encomendas e tentativas de login
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("EncomendasLoja", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 15;
        opt.QueueLimit = 0;
    });

    options.AddFixedWindowLimiter("LoginPolicy", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(5);
        opt.PermitLimit = 5;
        opt.QueueLimit = 0;
    });
});

// Configurar CORS (suporta o array Cors:AllowedOrigins ou Cors:OrigemPermitida)
var origensPermitidas = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (origensPermitidas is null || origensPermitidas.Length == 0)
{
    var origemUnica = builder.Configuration["Cors:OrigemPermitida"];
    origensPermitidas = !string.IsNullOrWhiteSpace(origemUnica)
        ? [origemUnica]
        : ["http://localhost:5000", "https://localhost:5001", "http://localhost:5194"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("PoliticaLoja", policy =>
    {
        policy.WithOrigins(origensPermitidas)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Configurar Controllers e serialização JSON (Enums em texto + ignorar ciclos)
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

builder.Services.AddEndpointsApiExplorer();

// Configurar Swagger com informação detalhada, comentários XML e suporte a Bearer JWT
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Gestão — Loja & Atelier",
        Version = "v1.0",
        Description = "API RESTful para gestão de inventário, preços escalonados (Aquisição, Grosso e Retalho), controlo transacional de vendas/reposições, encomendas online e exportação de relatórios.",
        Contact = new OpenApiContact
        {
            Name = "Liliana e Rui Atelier"
        }
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Introduz apenas o token JWT (sem escrever 'Bearer ' antes)."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });

    var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

// Aplica migrações pendentes, preenche dados iniciais (categorias, fornecedor, 3 produtos) e cria o Admin inicial
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.InicializarDadosAsync(db);

    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    await authService.GarantirAdminInicialAsync();
}

// Servir ficheiros estáticos da pasta wwwroot (index.html, artes-clientes e swagger-custom.css)
app.UseDefaultFiles();
app.UseStaticFiles();

// Cabeçalhos básicos de segurança HTTP
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.DocumentTitle = "Gestão de Stocks | Documentação API";
        options.InjectStylesheet("/swagger-custom.css");
        options.EnableFilter();
        options.DefaultModelsExpandDepth(-1);
    });
}

app.UseCors("PoliticaLoja");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();