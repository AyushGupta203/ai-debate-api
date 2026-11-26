using Xunit;
using AIDebate.Api.Services;

namespace AIDebate.Tests;

public class DebateOrchestratorTests
{
    
    [Fact]
    public void ParseResponse_ShouldReturnContentAndSummary_WhenDelimiterIsPresent()
    {
          var input = "My argument here. ### SUMMARY ### My summary here.";

          var result = DebateOrchestrator.ParseResponse(input);

          Assert.Equal("My argument here.", result.content);
            Assert.Equal("My summary here.", result.summary);

    }

    [Fact]

    public void ParseResponse_ShouldHandleMissingDelimiter()
    {
        var input = "Just an argument, no delimeter";
        var result = DebateOrchestrator.ParseResponse(input);

        Assert.Equal("Just an argument, no delimeter", result.content);
        Assert.Equal("No summary generated.", result.summary);
    }


    [Fact]

    public void ExtractJson_ShouldStripMarkdownFence()
    {
        var input =  "```json\n{\"outcome\":\"Go for it\"}\n```";

        var result = DebateOrchestrator.ExtractJson(input);
        Assert.Equal("{\"outcome\":\"Go for it\"}", result);
    }


}