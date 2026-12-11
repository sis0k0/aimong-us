using System.Text.Json.Serialization;
using AImongUs.Server.Ai;
using AImongUs.Server.Game;
using AImongUs.Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddSignalR(o => o.MaximumReceiveMessageSize = 256 * 1024) // drawings are bigger than the 32 KB default
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<GameOptions>(builder.Configuration.GetSection(GameOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RoomManager>();
builder.Services.AddSingleton<GameActions>();
builder.Services.AddHostedService<PhaseTicker>();

builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.Section));
builder.Services.AddSingleton<ILlmClient, VertexLlmClient>();
builder.Services.AddSingleton<AiWriter>();
builder.Services.AddSingleton<AiDoodler>();
builder.Services.AddHostedService<AiPlayerService>();

var clientOrigins = builder.Configuration.GetSection("ClientOrigins").Get<string[]>() ?? ["http://localhost:4200"];
builder.Services.AddCors(o => o.AddPolicy("client", p => p
    .WithOrigins(clientOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors("client");

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapHub<GameHub>("/hubs/game");

app.Run();
