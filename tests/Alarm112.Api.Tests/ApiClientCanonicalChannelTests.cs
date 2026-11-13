using System.Text.RegularExpressions;

namespace Alarm112.Api.Tests;

/// <summary>
/// Straznik kanalu wejscia: kazdy wlasny klient, narzedzie i test e2e uderza wylacznie
/// w kanon /api/v1/&lt;zasob&gt;. Serwer nadal obsluguje aliasy /api/&lt;zasob&gt; i /api/v26/&lt;zasob&gt;,
/// ale wlasny ruch nie moze z nich korzystac - inaczej licznik uzycia aliasow jest
/// samosprawczy i okno deprecacji nigdy sie nie domknie.
/// Swiadome wyjatki: trasy wlasne AdminWeb (/api/admin/*-proxy, /api/public/*, /api/ops/*,
/// /api/user/*), testy aliasow w tests/Alarm112.Api.Tests oraz skrypty z "v26" w nazwie.
/// </summary>
public sealed class ApiClientCanonicalChannelTests
{
    private const string CanonicalForm = "/api/v1/";
    private const string LegacyVersionForm = "/api/v26/";
    private const string UnversionedPattern = "/api/(?!v\\d)";

    [Theory]
    [InlineData("client-stride/Alarm112.Web/AlarmApiClient.cs")]
    [InlineData("client-stride/Alarm112.Game/Scripts/Network/SessionNetworkClient.cs")]
    [InlineData("client-stride/Alarm112.Game/Scripts/UI/RuntimeMapPresentation.cs")]
    [InlineData("src/Alarm112.AdminWeb/Services/DashboardDataFetcher.cs")]
    [InlineData("src/Alarm112.AdminWeb/Templates/Dashboard.html")]
    [InlineData("src/Alarm112.AdminWeb/Templates/UserDashboard.html")]
    [InlineData("tools/k6/load-test.js")]
    [InlineData("tools/docker-verify.ps1")]
    [InlineData("tools/verify-running.ps1")]
    [InlineData("tools/smoke-prod.sh")]
    [InlineData("tools/boot-local.sh")]
    [InlineData("tools/boot-local.ps1")]
    public void ClientOrToolFile_EveryApiReferenceIsCanonical(string relativePath)
    {
        var text = ReadRepositoryFile(relativePath);

        var unversioned = Regex.Matches(text, UnversionedPattern);
        Assert.True(
            unversioned.Count == 0,
            $"{relativePath}: pozostalo {unversioned.Count} odwolan API bez wersji, np. {FirstSnippet(text, unversioned)}.");

        Assert.True(
            !text.Contains(LegacyVersionForm, StringComparison.Ordinal),
            $"{relativePath}: klient nie moze bic w alias linii wydawniczej {LegacyVersionForm}.");

        Assert.True(
            text.Contains(CanonicalForm, StringComparison.Ordinal),
            $"{relativePath}: brak zadnego odwolania do kanonu {CanonicalForm} - straznik nie ma dowodu migracji.");
    }

    [Theory]
    [InlineData("src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs", "Async\\(\"/api/(?!v\\d)")]
    [InlineData("src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs", "\\$\"/api/(?!v\\d)")]
    [InlineData("src/Alarm112.AdminWeb/Endpoints/AdminProxyEndpoints.cs", "var path = \"/api/(?!v\\d)")]
    [InlineData("src/Alarm112.AdminWeb/wwwroot/js/admin.js", @"window\.API_BASE\) \+ '/api/(?!v\d)")]
    [InlineData("tests/e2e/tests/admin/admin-panel.spec.ts", @"\$\{API_BASE\}/api/(?!v\d)")]
    public void OutboundCallInsideOwnRouteTable_IsCanonical(string relativePath, string outboundPattern)
    {
        var text = ReadRepositoryFile(relativePath);

        var hits = Regex.Matches(text, outboundPattern);
        Assert.True(
            hits.Count == 0,
            $"{relativePath}: wyjscie do API bez wersji pod wzorcem {outboundPattern}, np. {FirstSnippet(text, hits)}");
    }

    [Fact]
    public void EndToEndApiSpecs_EveryReferenceIsCanonical()
    {
        var directory = Path.Combine(FindRepositoryRoot(), "tests", "e2e", "tests", "api");
        var files = Directory.GetFiles(directory, "*.spec.ts");
        Assert.NotEmpty(files);

        var offenders = new List<string>();
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            var hits = Regex.Matches(text, UnversionedPattern);
            if (hits.Count > 0)
            {
                offenders.Add($"{Path.GetFileName(file)}: {FirstSnippet(text, hits)}");
            }
        }

        Assert.True(offenders.Count == 0, "Specy e2e biola w alias bez wersji: " + string.Join(" | ", offenders));
    }

    [Fact]
    public void AliasV26_IsUsedOnlyByScriptsNamingV26()
    {
        var toolsRoot = Path.Combine(FindRepositoryRoot(), "tools");
        var files = Directory
            .EnumerateFiles(toolsRoot)
            .Concat(Directory.EnumerateFiles(Path.Combine(toolsRoot, "k6")));

        var offenders = new List<string>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            if (name.Contains("v26", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (File.ReadAllText(file).Contains(LegacyVersionForm, StringComparison.Ordinal))
            {
                offenders.Add(name);
            }
        }

        Assert.True(offenders.Count == 0, "Alias v26 poza skryptami z v26 w nazwie: " + string.Join(", ", offenders));
    }

    private static string FirstSnippet(string text, MatchCollection matches)
    {
        if (matches.Count == 0)
        {
            return "brak";
        }

        var match = matches[0];
        var start = Math.Max(0, match.Index - 24);
        var length = Math.Min(text.Length - start, match.Length + 48);
        return text[start..(start + length)].Replace('\n', ' ').Replace('\r', ' ');
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"Brak pliku {relativePath} - straznik kanalu nie ma czego sprawdzic.");
        return File.ReadAllText(path);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Alarm112.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent!;
        }

        return AppContext.BaseDirectory;
    }
}