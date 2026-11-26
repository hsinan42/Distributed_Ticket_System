using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Ticketing.Tests;

/// <summary>
/// Each service is a single project, so the compiler lets any folder use any other one. These
/// tests read the source files and keep the dependencies between the layer folders one-way.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly string[] Services =
        ["EventService", "IdentityService", "OrderService", "PaymentService", "ReservationService"];

    /// <summary>What the code in each layer folder must never mention.</summary>
    private static readonly Dictionary<string, Regex> Forbidden = new()
    {
        ["Domain"] = new(@"\b(Business|Infrastructure|Api)\.|Microsoft\.(EntityFrameworkCore|AspNetCore|Extensions)|\bNpgsql\b"),
        ["Business"] = new(@"\b(Infrastructure|Api)\.|Microsoft\.(EntityFrameworkCore|AspNetCore)|\bNpgsql\b"),
        // Infrastructure implements the abstractions; it does not reach into the use cases.
        ["Infrastructure"] = new(@"\bApi\.|\bBusiness\.(Concretes|Services|Sagas)\b"),
        // Endpoints go through Business and never touch storage.
        ["Api"] = new(@"\bInfrastructure\.|Microsoft\.EntityFrameworkCore|\bNpgsql\b")
    };

    private static readonly Regex Comments = new(@"//[^\n]*|/\*[\s\S]*?\*/");

    private static readonly string Backend = Path.Combine(FindRepositoryRoot(), "backend");

    [Fact]
    public void Layers_depend_only_in_the_allowed_direction()
    {
        var violations = new List<string>();

        foreach (var service in Services)
        {
            foreach (var file in SourceFiles(service))
            {
                var layer = file.Split('/')[0];

                if (Forbidden.ContainsKey(layer))
                {
                    var source = File.ReadAllText(Path.Combine(Backend, service, file));
                    violations.AddRange(
                        Violations(layer, source).Select(x => $"{service}/{file} mentions {x}"));
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Every_source_file_belongs_to_a_layer()
    {
        foreach (var service in Services)
        {
            var files = SourceFiles(service);

            Assert.NotEmpty(files);
            Assert.All(files, file => Assert.True(
                file == "Program.cs" || Forbidden.ContainsKey(file.Split('/')[0]),
                $"{service}/{file} is outside Domain, Business, Infrastructure and Api."));
        }
    }

    [Fact]
    public void Services_share_code_only_through_the_Shared_project()
    {
        foreach (var service in Services)
        {
            var references = XDocument
                .Load(Path.Combine(Backend, service, $"{service}.csproj"))
                .Descendants("ProjectReference")
                .Select(x => Path.GetFileName(x.Attribute("Include")!.Value.Replace('\\', '/')));

            Assert.Equal(["Shared.csproj"], references);
        }
    }

    [Theory]
    [InlineData("Domain", "using EventService.Business.DTOs;")]
    [InlineData("Domain", "using Microsoft.EntityFrameworkCore;")]
    [InlineData("Business", "using OrderService.Infrastructure.Persistence;")]
    [InlineData("Infrastructure", "var gap = Business.Concretes.ShowtimeManager.Turnaround;")]
    [InlineData("Api", "using ReservationService.Infrastructure.Repositories;")]
    public void A_forbidden_reference_is_detected(string layer, string source)
        => Assert.NotEmpty(Violations(layer, source));

    [Theory]
    [InlineData("Domain", "// The Business.Concretes layer calls this.")]
    [InlineData("Business", "using OrderService.Business.Abstractions;")]
    [InlineData("Infrastructure", "using EventService.Business.Abstractions;")]
    public void An_allowed_reference_passes(string layer, string source)
        => Assert.Empty(Violations(layer, source));

    private static IEnumerable<string> Violations(string layer, string source)
        => Forbidden[layer].Matches(Comments.Replace(source, string.Empty)).Select(x => x.Value);

    /// <summary>Paths relative to the service folder, with forward slashes.</summary>
    private static List<string> SourceFiles(string service)
    {
        var root = Path.Combine(Backend, service);

        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(root, x).Replace('\\', '/'))
            .Where(x => !x.StartsWith("bin/") && !x.StartsWith("obj/"))
            .ToList();
    }

    private static string FindRepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "global.json")))
                return folder.FullName;
        }

        throw new InvalidOperationException("The repository root (global.json) was not found.");
    }
}
