using AgentPlatform.Api.Persistence;
using Xunit;

namespace AgentPlatform.Api.Tests.Persistence;

public sealed class JsonFileConversationStoreTests
{
    [Fact]
    public async Task ConversationsAndToolHistorySurviveStoreRecreationAndRemainOwnerScoped()
    {
        var directory = Path.Combine(Path.GetTempPath(), "agent-platform-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "history.json");
        try
        {
            var first = new JsonFileConversationStore(path);
            var conversation = await first.CreateAsync("issuer|subject-a", "tenant-a");
            conversation = await first.AppendTurnAsync("issuer|subject-a", "tenant-a", conversation.Id, "synthetic question", "synthetic answer");
            await first.RecordToolExecutionAsync("issuer|subject-a", "tenant-a", conversation.Id, "catalog.search", "succeeded");

            var restarted = new JsonFileConversationStore(path);
            var loaded = await restarted.GetAsync("issuer|subject-a", "tenant-a", conversation.Id);
            Assert.NotNull(loaded);
            Assert.Equal(new[] { "user", "assistant" }, loaded.Messages.Select(item => item.Role));
            Assert.Contains(loaded.ToolExecutions!, item => item.ToolId == "catalog.search" && item.Outcome == "succeeded");
            Assert.Single(await restarted.ListAsync("issuer|subject-a", "tenant-a"));
            Assert.Empty(await restarted.ListAsync("issuer|subject-b", "tenant-a"));
            Assert.Null(await restarted.GetAsync("issuer|subject-a", "tenant-b", conversation.Id));
            Assert.Contains("catalog.search", await File.ReadAllTextAsync(path));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
