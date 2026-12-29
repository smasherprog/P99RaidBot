using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using P99RaidBot;
using P99RaidBot.Audio;
using P99RaidBot.Chain;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(new DiscordSocketConfig
{
    // GuildVoiceStates shows who is in which voice channel. GuildMessages reports when the panel gets deleted.
    GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildVoiceStates | GatewayIntents.GuildMessages,
    // Discord rejects voice connections without libdave, so fail clearly if it's missing.
    EnableVoiceDaveEncryption = true
});
builder.Services.AddSingleton<DiscordSocketClient>();
builder.Services.AddSingleton(sp => new InteractionService(sp.GetRequiredService<DiscordSocketClient>()));

builder.Services.AddSingleton(new ClipLibrary(Path.Combine(AppContext.BaseDirectory, "Audio", "Clips")));
builder.Services.AddSingleton<DiscordVoice>();
builder.Services.AddSingleton(sp => new ChainStore(
    Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Storage:Path"] ?? "data"),
    sp.GetRequiredService<ILogger<ChainStore>>()));
builder.Services.AddSingleton<ChainService>();
builder.Services.AddHostedService<BotService>();

var app = builder.Build();

app.MapGet("/", () => "P99RaidBot is running");
app.MapGet("/health", (DiscordSocketClient client) =>
    client.ConnectionState == ConnectionState.Connected
        ? Results.Text("connected")
        : Results.Text(client.ConnectionState.ToString().ToLowerInvariant(), statusCode: StatusCodes.Status503ServiceUnavailable));

app.Run();
