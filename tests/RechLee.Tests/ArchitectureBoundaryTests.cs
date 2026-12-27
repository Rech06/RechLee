using System.Reflection;
using System.Text.Json;

namespace RechLee.Tests;

/// <summary>
/// Clean Architecture katman sınırlarını ve proje bağımlılık yönlerini doğrular.
/// </summary>
public sealed class ArchitectureBoundaryTests
{
    private const string DomainAssemblyName = "RechLee.Domain";
    private const string ApplicationAssemblyName = "RechLee.Application";
    private const string InfrastructureAssemblyName = "RechLee.Infrastructure";
    private const string ApiAssemblyName = "RechLee.API";

    private static readonly string[] _forbiddenDomainPrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore",
        "Microsoft.Extensions.Identity",
        "Microsoft.AspNetCore.Identity",
        "CloudinaryDotNet",
        ApplicationAssemblyName,
        InfrastructureAssemblyName,
        ApiAssemblyName
    ];

    private static readonly string[] _forbiddenApplicationPrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore",
        "Microsoft.AspNetCore.SignalR",
        "Microsoft.Extensions.Identity",
        "Microsoft.AspNetCore.Identity",
        "CloudinaryDotNet",
        InfrastructureAssemblyName,
        ApiAssemblyName
    ];

    [Fact]
    public void DomainAssembly_WhenLoaded_ShouldNotReferenceForbiddenLayersOrFrameworks()
    {
        // Arrange
        var domainAssembly = Assembly.Load(DomainAssemblyName);

        // Act
        var referencedNames = GetReferencedAssemblyNames(domainAssembly);

        // Assert
        AssertNoForbiddenPrefix(referencedNames, _forbiddenDomainPrefixes);
    }

    [Fact]
    public void ApplicationAssembly_WhenLoaded_ShouldNotReferenceInfrastructureOrPresentationFrameworks()
    {
        // Arrange
        var applicationAssembly = Assembly.Load(ApplicationAssemblyName);

        // Act
        var referencedNames = GetReferencedAssemblyNames(applicationAssembly);

        // Assert
        AssertNoForbiddenPrefix(referencedNames, _forbiddenApplicationPrefixes);
    }

    [Fact]
    public void InfrastructureAssembly_WhenLoaded_ShouldNotReferenceApiAssembly()
    {
        // Arrange
        var infrastructureAssembly = Assembly.Load(InfrastructureAssemblyName);

        // Act
        var referencedNames = GetReferencedAssemblyNames(infrastructureAssembly);

        // Assert
        AssertNoForbiddenPrefix(referencedNames, [ApiAssemblyName]);
    }

    [Fact]
    public void ApiAssembly_WhenLoaded_ShouldExposeEntryPointProgram()
    {
        // Arrange
        var apiAssembly = Assembly.Load(ApiAssemblyName);

        // Act
        var programType = apiAssembly.GetType($"{ApiAssemblyName}.Program");

        // Assert
        Assert.NotNull(programType);
    }

    [Fact]
    public void DomainProject_InDependencyGraph_ShouldHaveZeroDependencies()
    {
        // Arrange
        var dependencies = GetDeclaredDependencies(DomainAssemblyName);

        // Act & Assert
        Assert.Empty(dependencies);
    }

    [Theory]
    [InlineData(ApplicationAssemblyName, new[] { DomainAssemblyName })]
    [InlineData(InfrastructureAssemblyName, new[] { ApplicationAssemblyName, DomainAssemblyName })]
    [InlineData(ApiAssemblyName, new[] { ApplicationAssemblyName, InfrastructureAssemblyName })]
    public void LayerProject_InDependencyGraph_ShouldOnlyReferenceAllowedInternalLayers(
        string projectName,
        string[] expectedProjectReferences)
    {
        // Arrange
        var dependencies = GetDeclaredDependencies(projectName);

        // Act
        var internalReferences = dependencies
            .Where(name => name.StartsWith("RechLee.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var expectedSorted = expectedProjectReferences
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        // Assert
        Assert.Equal(expectedSorted, internalReferences);

        if (string.Equals(projectName, ApplicationAssemblyName, StringComparison.Ordinal))
        {
            AssertNoForbiddenPrefix(dependencies, _forbiddenApplicationPrefixes);
        }
    }

    [Fact]
    public void MessagingAndAudioFeatures_ShouldResideInExpectedCleanArchitectureLayers()
    {
        // Arrange
        var domainAssembly = Assembly.Load(DomainAssemblyName);
        var applicationAssembly = Assembly.Load(ApplicationAssemblyName);
        var infrastructureAssembly = Assembly.Load(InfrastructureAssemblyName);
        var apiAssembly = Assembly.Load(ApiAssemblyName);

        // Act
        var conversationType = domainAssembly.GetType("RechLee.Domain.Entities.Conversation");
        var messageType = domainAssembly.GetType("RechLee.Domain.Entities.Message");
        var messageServiceInterface = applicationAssembly.GetType("RechLee.Application.Services.Messages.IMessageService");
        var messageServiceImpl = applicationAssembly.GetType("RechLee.Application.Services.Messages.MessageService");
        var messageReadRepoImpl = infrastructureAssembly.GetType("RechLee.Infrastructure.Persistence.Repositories.MessageReadRepository");
        var messagesController = apiAssembly.GetType("RechLee.API.Controllers.MessagesController");
        var postDto = applicationAssembly.GetType("RechLee.Application.DTOs.Posts.PostDto");

        // Assert
        Assert.NotNull(conversationType);
        Assert.NotNull(messageType);
        Assert.NotNull(messageServiceInterface);
        Assert.NotNull(messageServiceImpl);
        Assert.NotNull(messageReadRepoImpl);
        Assert.NotNull(messagesController);
        Assert.NotNull(postDto?.GetProperty("AudioUrl"));

        // Controller doğrudan DbContext veya Repository almamalı
        var ctorParamTypes = messagesController.GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .ToArray();
        Assert.Equal([messageServiceInterface], ctorParamTypes);
    }

    [Fact]
    public void RealtimeAndSignalRFeatures_ShouldResideInExpectedCleanArchitectureLayers()
    {
        // Arrange
        var applicationAssembly = Assembly.Load(ApplicationAssemblyName);
        var apiAssembly = Assembly.Load(ApiAssemblyName);

        // Act
        var realtimeNotifierInterface = applicationAssembly.GetType("RechLee.Application.Abstractions.Realtime.IRealtimeNotifier");
        var nullRealtimeNotifier = applicationAssembly.GetType("RechLee.Application.Abstractions.Realtime.NullRealtimeNotifier");
        var chatHub = apiAssembly.GetType("RechLee.API.Hubs.ChatHub");
        var signalRNotifier = apiAssembly.GetType("RechLee.API.Services.SignalRRealtimeNotifier");
        var appReferences = GetReferencedAssemblyNames(applicationAssembly);
        var appDeps = GetDeclaredDependencies(ApplicationAssemblyName);

        // Assert
        Assert.NotNull(realtimeNotifierInterface);
        Assert.NotNull(nullRealtimeNotifier);
        Assert.NotNull(chatHub);
        Assert.NotNull(signalRNotifier);
        Assert.True(realtimeNotifierInterface.IsInterface);
        Assert.True(realtimeNotifierInterface.IsAssignableFrom(signalRNotifier));
        Assert.True(realtimeNotifierInterface.IsAssignableFrom(nullRealtimeNotifier));

        Assert.DoesNotContain(appReferences, name => name.Contains("SignalR", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(appReferences, name => name.Contains("AspNetCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(appDeps, name => name.Contains("SignalR", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(appDeps, name => name.Contains("AspNetCore", StringComparison.OrdinalIgnoreCase));
    }

    private static string[] GetReferencedAssemblyNames(Assembly assembly)
    {
        return assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
    }

    private static void AssertNoForbiddenPrefix(IEnumerable<string> dependencies, IEnumerable<string> forbiddenPrefixes)
    {
        foreach (var dependency in dependencies)
        {
            foreach (var prefix in forbiddenPrefixes)
            {
                Assert.False(
                    dependency.StartsWith(prefix, StringComparison.OrdinalIgnoreCase),
                    $"Yasaklı bağımlılık tespit edildi: '{dependency}' ('{prefix}' ön ekiyle eşleşiyor).");
            }
        }
    }

    private static string[] GetDeclaredDependencies(string projectName)
    {
        var depsFilePath = Path.Combine(AppContext.BaseDirectory, "RechLee.Tests.deps.json");
        Assert.True(File.Exists(depsFilePath), $"Bağımlılık dosyası bulunamadı: {depsFilePath}");

        using var stream = File.OpenRead(depsFilePath);
        using var document = JsonDocument.Parse(stream);

        var targetsElement = document.RootElement.GetProperty("targets");
        foreach (var targetFramework in targetsElement.EnumerateObject())
        {
            foreach (var library in targetFramework.Value.EnumerateObject())
            {
                if (!library.Name.StartsWith($"{projectName}/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!library.Value.TryGetProperty("dependencies", out var depsElement))
                {
                    return [];
                }

                return depsElement
                    .EnumerateObject()
                    .Select(dep => dep.Name)
                    .ToArray();
            }
        }

        Assert.Fail($"'{projectName}' hedefi deps.json içinde bulunamadı.");
        return [];
    }
}
