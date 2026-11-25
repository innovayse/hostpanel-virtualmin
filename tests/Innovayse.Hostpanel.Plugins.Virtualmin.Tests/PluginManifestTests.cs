using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin published by Innovayse, and the id the code carries.
    /// </summary>
    [Fact]
    public void Manifest_Header_DeclaresAV2ProvisioningPluginByInnovayse()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(VirtualminPanelPlugin.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the panel, login and packages capabilities, and the plugin class implements the interfaces those
    /// promises mean.
    /// </summary>
    [Fact]
    public void Manifest_Capabilities_DeclareThePanelLoginAndPackagesCapabilities()
    {
        var manifest = Load();

        Assert.Equal(
            new[]
            {
                PluginCapabilities.ProvisioningPanel,
                PluginCapabilities.ProvisioningPanelLogin,
                PluginCapabilities.ProvisioningPanelPackages,
            },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IProvisioningPanelLoginPlugin).IsAssignableFrom(typeof(VirtualminPanelPlugin)));
        Assert.True(typeof(IProvisioningPanelPackagesPlugin).IsAssignableFrom(typeof(VirtualminPanelPlugin)));
        Assert.True(typeof(IProvisioningPanelPlugin).IsAssignableFrom(typeof(VirtualminPanelPlugin)));
    }

    /// <summary>The server module list is valid for the host and names the module this plugin serves.</summary>
    [Fact]
    public void Manifest_ServerModules_AreValidAndNameTheModule()
    {
        var manifest = Load();

        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
        Assert.Equal(new[] { "virtualmin" }, manifest.ServerModules.ToArray());
    }

    /// <summary>
    /// The plugin declares no route, because the host calls a panel plugin through its interface only.
    /// </summary>
    [Fact]
    public void Manifest_Api_DeclaresNoRoutes()
    {
        var api = Load().Api;

        Assert.Empty(api.Callbacks);
        Assert.Empty(api.Client);
        Assert.Empty(api.Admin);
    }

    /// <summary>
    /// The plugin reads no setting: the server and its credentials arrive in each call, so the manifest declares none.
    /// </summary>
    [Fact]
    public void Manifest_Settings_DeclareNone()
    {
        Assert.Empty(Load().GetSettings());
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_Assembly_IsBuiltAgainstSdkThree()
    {
        var references = typeof(VirtualminPanelPlugin).Assembly.GetReferencedAssemblies();
        var sdk = references.Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>The entry point names the plugin class, and that class implements the provisioning contract.</summary>
    [Fact]
    public void Manifest_EntryPoint_IsThePanelPlugin()
    {
        var type = typeof(VirtualminPanelPlugin).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(VirtualminPanelPlugin), type);
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The host builds the plugin with its configuration and takes the other arguments from its services, so the one
    /// public constructor is that.
    /// </summary>
    [Fact]
    public void Plugin_PublicConstructor_TakesWhatTheHostProvides()
    {
        var constructor = Assert.Single(typeof(VirtualminPanelPlugin).GetConstructors());

        Assert.Equal(
            new[] { typeof(IConfiguration), typeof(ILoggerFactory), typeof(IPanelTransport) },
            constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(VirtualminPanelPlugin).Assembly.GetName().Version!;

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships
    /// and is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginRepository.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = System.Xml.Linq.XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script",
            "foreignObject",
            "iframe",
            "object",
            "embed",
            "image",
            "a",
            "animate",
            "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                var name = attribute.Name.LocalName;
                Assert.False(
                    name.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {name} is not allowed.");

                if (name != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    /// <summary>Loads the manifest as written in the plugin folder.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginRepository.ManifestText(), Options)!;
    }

    /// <summary>
    /// The plugin asks the transport for the client of a server (SDK 3.7.0), declares the login capability (SDK
    /// 3.9.0) and builds the address with the shared address helper and lists packages (SDK 3.11.0), so it needs a
    /// host that reads all of it: 0.9.0, the first host release on SDK 3.11.0. An older
    /// host would throw a missing method error or refuse the manifest.
    /// </summary>
    [Fact]
    public void Manifest_MinHostVersion_IsTheFirstHostThatReadsTheDeclaredCapabilities()
    {
        var manifest = Load();

        Assert.Equal("0.9.0", manifest.MinHostVersion);
    }
}
