# Private Repo Eval Suite

Run new models or agent configurations against these historical tasks and score **Pass Rate** and **Token Cost**:

1. **[Bugfix] Example bug from git history** — Base commit: `76bf259` | Verify: `dotnet test tests/AgentPlatform.Api.Tests/AgentPlatform.Api.Tests.csproj --configuration Release && npm --prefix web test -- --run`
