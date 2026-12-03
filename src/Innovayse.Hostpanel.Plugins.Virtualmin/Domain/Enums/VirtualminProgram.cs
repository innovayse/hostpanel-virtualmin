namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

/// <summary>
/// The remote API programs this plugin calls. The wire name of each one is written once, in the Infrastructure layer.
/// </summary>
internal enum VirtualminProgram
{
    /// <summary>Creates a virtual server together with its owner account.</summary>
    CreateDomain = 1,

    /// <summary>Disables a virtual server, which is what suspending an account means on this panel.</summary>
    DisableDomain = 2,

    /// <summary>Enables a disabled virtual server again.</summary>
    EnableDomain = 3,

    /// <summary>Deletes a virtual server and its data.</summary>
    DeleteDomain = 4,

    /// <summary>Changes a virtual server: its plan or its password.</summary>
    ModifyDomain = 5,

    /// <summary>Lists virtual servers with their details.</summary>
    ListDomains = 6,

    /// <summary>Lists the plans (packages) the panel offers.</summary>
    ListPlans = 7,

    /// <summary>Makes a link that signs a browser in as the owner of a virtual server.</summary>
    CreateLoginLink = 8,

    /// <summary>Reports facts about the panel and the machine it runs on, among them its version.</summary>
    Info = 9,

    /// <summary>Requests a Let's Encrypt certificate for a virtual server.</summary>
    GenerateLetsEncryptCert = 10,
}
