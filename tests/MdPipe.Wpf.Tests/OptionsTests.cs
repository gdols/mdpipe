using System.Globalization;
using System.IO;
using FluentAssertions;
using MdPipe.Core.Models;
using MdPipe.Wpf;
using MdPipe.Wpf.Resources;
using MdPipe.Wpf.ViewModels;

namespace MdPipe.Wpf.Tests;

/// <summary>
/// The Options and what they turn into. The rule all of it serves: private unless the user turns
/// something on, one switch turns everything off, and a key never sits in settings.json readable.
/// </summary>
[Collection("ui-strings")]
public sealed class OptionsTests : IDisposable
{
    private readonly CultureInfo? _previousCulture = Strings.Culture;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mdpipe-options-tests", Guid.NewGuid().ToString("N"));

    public OptionsTests()
    {
        Strings.Culture = new CultureInfo("en");
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        Strings.Culture = _previousCulture;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private UserSettings Settings() => UserSettings.Load(Path.Combine(_dir, "settings.json"));

    [Fact]
    public void ANewInstall_IsPrivate()
    {
        Settings().ToWorkerOptions().Should().Be(WorkerOptions.Private);
    }

    [Fact]
    public void ThePrivateSwitch_TurnsEverythingOff_ButKeepsWhatWasFilledIn()
    {
        var settings = Settings();
        settings.Web = true;
        settings.Images = ImageReader.OpenAi;
        settings.Connected = false;

        settings.ToWorkerOptions().IsPrivate.Should().BeTrue();

        settings.Connected = true;
        settings.ToWorkerOptions().Should().Match<WorkerOptions>(o => o.Web && o.Images == ImageReader.OpenAi);
    }

    [Fact]
    public void Ollama_IsReachedThroughItsOpenAiStyleAddress()
    {
        var settings = Settings();
        settings.Connected = true;
        settings.Images = ImageReader.Ollama;
        settings.OllamaUrl = "http://localhost:11434/";

        var options = settings.ToWorkerOptions();

        options.LlmUrl.Should().Be("http://localhost:11434/v1");
        options.NetworkScope.Should().Be("local", "Ollama here needs this computer and nothing else");
    }

    [Theory]
    [InlineData("\"Gemini\"")]   // a reader a later MdPipe might add
    [InlineData("7")]
    [InlineData("null")]
    public void AnImageReaderItDoesntKnow_LeavesTheRestOfTheSettingsAlone(string images)
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, $$"""{"OutputFolder":"D:/out","Language":"de","Images":{{images}}}""");

        var settings = UserSettings.Load(path);

        settings.OutputFolder.Should().Be("D:/out");
        settings.Language.Should().Be("de");
        settings.Images.Should().Be(ImageReader.None);
    }

    [Fact]
    public void AKey_IsSavedEncrypted_AndReadBackForTheWorker()
    {
        var settings = Settings();
        var options = new OptionsViewModel(settings)
        {
            Connected = true, ReadImages = true, UseOpenAi = true, NewOpenAiKey = "sk-very-secret"
        };

        options.TryApplyTo(settings).Should().BeTrue();
        settings.Save();

        File.ReadAllText(settings.FilePath).Should().NotContain("sk-very-secret");
        Settings().ToWorkerOptions().LlmKey.Should().Be("sk-very-secret");
    }

    [Fact]
    public void AKeyThatCantBeRead_IsTreatedAsNoKey()
    {
        Secrets.Reveal("not something DPAPI wrote").Should().BeNull();
        Secrets.Reveal(Secrets.Protect("abc")).Should().Be("abc");
    }

    [Theory]
    [InlineData(ImageReader.OpenAi)]
    [InlineData(ImageReader.Azure)]
    public void AServiceSwitchedOnWithoutItsKey_CantBeSaved(ImageReader provider)
    {
        var settings = Settings();
        settings.AzureEndpoint = "https://example.cognitiveservices.azure.com/";
        var options = new OptionsViewModel(settings)
        {
            Connected = true, ReadImages = true, UseOpenAi = provider == ImageReader.OpenAi, UseAzure = provider == ImageReader.Azure
        };

        options.CheckBeforeSaving().Should().BeFalse();
        options.Error.Should().NotBeNullOrEmpty();
        options.TryApplyTo(settings).Should().BeFalse();
        settings.Connected.Should().BeFalse("nothing changes until it can be saved whole");
    }

    [Theory]
    [InlineData(ImageReader.OpenAi, "http://api.example.com/v1")]
    [InlineData(ImageReader.Azure, "http://example.cognitiveservices.azure.com/")]
    public void AKeyGoingOutOverPlainHttp_CantBeSaved(ImageReader provider, string address)
    {
        var settings = Settings();
        var options = new OptionsViewModel(settings)
        {
            Connected = true, ReadImages = true, UseOpenAi = provider == ImageReader.OpenAi, UseAzure = provider == ImageReader.Azure,
            OpenAiUrl = address, AzureEndpoint = address, NewOpenAiKey = "sk-test", NewAzureKey = "azure-test"
        };

        options.CheckBeforeSaving().Should().BeFalse();
        options.Error.Should().Be(Strings.NeedsHttps);
        options.TryApplyTo(settings).Should().BeFalse();
        settings.OpenAiKey.Should().BeNull("nothing is saved until it can be saved whole");
    }

    [Theory]
    [InlineData("https://api.example.com/v1")]
    [InlineData("http://localhost:1234/v1")]   // a local server never puts the key on the network
    [InlineData("http://127.0.0.1:8080/v1")]
    public void AnEncryptedOrLocalAddress_IsFine(string address)
    {
        var options = new OptionsViewModel(Settings())
        {
            Connected = true, ReadImages = true, UseOpenAi = true, OpenAiUrl = address, NewOpenAiKey = "sk-test"
        };

        options.CheckBeforeSaving().Should().BeTrue();
    }

    [Fact]
    public void OllamaOnAnotherMachineAtHome_CanStillUseHttp()
    {
        var options = new OptionsViewModel(Settings())
        {
            Connected = true, ReadImages = true, UseOllama = true, OllamaUrl = "http://192.168.1.20:11434"
        };

        options.CheckBeforeSaving().Should().BeTrue();
    }

    [Fact]
    public void AKeyAlreadySaved_DoesntHaveToBeTypedAgain()
    {
        var settings = Settings();
        settings.OpenAiKey = Secrets.Protect("sk-saved");

        var options = new OptionsViewModel(settings) { Connected = true, ReadImages = true, UseOpenAi = true };

        options.CheckBeforeSaving().Should().BeTrue();
        options.TryApplyTo(settings);
        Secrets.Reveal(settings.OpenAiKey).Should().Be("sk-saved");
    }

    [Fact]
    public void WhileItIsPrivate_TheFeaturesCantBeTouched()
    {
        var options = new OptionsViewModel(Settings());

        options.FeaturesEnabled.Should().BeFalse();
        options.ProvidersEnabled.Should().BeFalse();

        options.Connected = true;
        options.FeaturesEnabled.Should().BeTrue();
        options.ProvidersEnabled.Should().BeFalse("reading images is still off");

        options.ReadImages = true;
        options.OllamaEnabled.Should().BeTrue();
        options.OpenAiEnabled.Should().BeFalse();
    }
}
