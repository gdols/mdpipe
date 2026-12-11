using FluentAssertions;
using MdPipe.Core.Models;
using MdPipe.Core.Services;

namespace MdPipe.Core.Tests;

public class WorkerOptionsTests
{
    [Fact]
    public void ByDefault_TheWorkerHasNoNetworkAtAll()
    {
        WorkerOptions.Private.IsPrivate.Should().BeTrue();
        WorkerOptions.Private.ToEnvironment().Should().Equal(new Dictionary<string, string> { ["MDPIPE_NETWORK"] = "none" });
        WorkerOptions.Private.RequiredFeatures.Should().BeEmpty();
    }

    [Theory]
    [InlineData("http://localhost:11434/v1", "local")]
    [InlineData("http://127.0.0.1:11434/v1", "local")]
    [InlineData("http://192.168.1.20:11434/v1", "any")]   // Ollama on another machine is the network
    public void Ollama_OnThisComputer_OnlyGetsThisComputer(string url, string scope)
    {
        new WorkerOptions { Images = ImageReader.Ollama, LlmUrl = url }.NetworkScope.Should().Be(scope);
    }

    [Theory]
    [InlineData(false, ImageReader.OpenAi)]
    [InlineData(false, ImageReader.Azure)]
    [InlineData(true, ImageReader.Azure)]
    public void ReadingImagesOnline_OpensTheNetworkForYourFiles(bool web, ImageReader images)
    {
        var options = new WorkerOptions { Web = web, Images = images };
        options.NetworkScope.Should().Be("any");
        options.GoesOnline.Should().BeTrue();
    }

    [Theory]
    [InlineData(ImageReader.None, "none")]
    [InlineData(ImageReader.Ollama, "local")]
    public void WebPages_DontOpenTheNetworkForYourOwnFiles(ImageReader images, string scope)
    {
        var options = new WorkerOptions { Web = true, Images = images, LlmUrl = "http://localhost:11434/v1" };

        options.NetworkScope.Should().Be(scope);
        options.ToEnvironment()["MDPIPE_WEB"].Should().Be("1");
        options.GoesOnline.Should().BeTrue("the web pages themselves still go through the proxy");
    }

    [Fact]
    public void PrivateAndOllamaHere_NeverGoOnline()
    {
        WorkerOptions.Private.GoesOnline.Should().BeFalse();
        new WorkerOptions { Images = ImageReader.Ollama, LlmUrl = "http://localhost:11434/v1" }
            .GoesOnline.Should().BeFalse();
    }

    [Fact]
    public void TheKeysTravelInTheEnvironment_NotOnTheCommandLine()
    {
        var env = new WorkerOptions
        {
            Images = ImageReader.OpenAi, LlmUrl = "https://api.openai.com/v1", LlmModel = "gpt-4o-mini", LlmKey = "sk-test"
        }.ToEnvironment();

        env["MDPIPE_IMAGES"].Should().Be("openai");
        env["MDPIPE_LLM_KEY"].Should().Be("sk-test");
        env["MDPIPE_LLM_MODEL"].Should().Be("gpt-4o-mini");
    }

    [Fact]
    public void EachFeature_AsksForItsOwnPackages()
    {
        new WorkerOptions { Web = true, Images = ImageReader.Ollama }.RequiredFeatures
            .Should().Equal("web", "images-llm");
        new WorkerOptions { Images = ImageReader.Azure }.RequiredFeatures.Should().Equal("images-azure");
    }

    [Theory]
    [InlineData("https://es.wikipedia.org/wiki/Markdown", "es.wikipedia.org-wiki-Markdown")]
    [InlineData("https://www.youtube.com/watch?v=abc", "youtube.com-watch")]
    [InlineData("https://gdols.dev/", "gdols.dev")]
    [InlineData("https://example.com/a%20b/c:d", "example.com-a b-c-d")]
    [InlineData("not an address", "web-page")]
    public void AWebAddress_BecomesAFileName(string url, string name)
    {
        WebAddresses.FileNameFor(url).Should().Be(name);
    }

    [Fact]
    public void AVeryLongAddress_StillMakesAShortName()
    {
        WebAddresses.FileNameFor("https://example.com/" + new string('x', 300)).Length.Should().BeLessThanOrEqualTo(80);
    }
}
