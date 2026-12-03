using AgentPlatform.Api;

var builder = WebApplication.CreateBuilder(args);
var app = AgentPlatformApplication.Build(builder);
app.Run();
