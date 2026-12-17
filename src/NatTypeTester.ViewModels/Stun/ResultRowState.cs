using DotNetCampus.Localizations;

namespace NatTypeTester.ViewModels.Stun;

public readonly record struct ResultRowState(string Text, string? Description, bool HasResult = true)
{
	private const string EndpointIndependent = "Endpoint-Independent";
	private const string AddressDependent = "Address-Dependent";
	private const string AddressAndPortDependent = "Address and Port-Dependent";

	private static ResultRowState Empty => new("—", null, false);

	private static ResultRowState Unsupported => new(NatTypeTesterLanguage.Current.UnsupportedServer, NatTypeTesterLanguage.Current.UnsupportedDescription);

	internal static ResultRowState From(BindingTestResult result)
	{
		ILocalizedValues language = NatTypeTesterLanguage.Current;
		return result switch
		{
			BindingTestResult.Unknown => Empty,
			BindingTestResult.UnsupportedServer => Unsupported,
			BindingTestResult.Success => new(language.TestSuccess, language.BindingSuccessDescription),
			BindingTestResult.Fail => new(language.TestFailed, language.BindingFailedDescription)
		};
	}

	internal static ResultRowState From(MappingBehavior result, BindingTestResult? bindingFailure)
	{
		if (bindingFailure is { } failure)
		{
			return From(failure);
		}

		ILocalizedValues language = NatTypeTesterLanguage.Current;
		return result switch
		{
			MappingBehavior.Unknown => Empty,
			MappingBehavior.UnsupportedServer => Unsupported,
			MappingBehavior.Fail => new(language.TestFailed, language.MappingFailedDescription),
			MappingBehavior.Direct => new("Direct", language.DirectDescription),
			MappingBehavior.EndpointIndependent => new(EndpointIndependent, language.MappingIndependentDescription),
			MappingBehavior.AddressDependent => new(AddressDependent, language.MappingAddressDescription),
			MappingBehavior.AddressAndPortDependent => new(AddressAndPortDependent, language.MappingPortDescription)
		};
	}

	internal static ResultRowState From(FilteringBehavior result, BindingTestResult? bindingFailure)
	{
		if (bindingFailure is { } failure)
		{
			return From(failure);
		}

		ILocalizedValues language = NatTypeTesterLanguage.Current;
		return result switch
		{
			FilteringBehavior.Unknown or FilteringBehavior.None => Empty,
			FilteringBehavior.UnsupportedServer => Unsupported,
			FilteringBehavior.EndpointIndependent => new(EndpointIndependent, language.FilteringIndependentDescription),
			FilteringBehavior.AddressDependent => new(AddressDependent, language.FilteringAddressDescription),
			FilteringBehavior.AddressAndPortDependent => new(AddressAndPortDependent, language.FilteringPortDescription)
		};
	}

	internal static ResultRowState From(NatType result)
	{
		ILocalizedValues language = NatTypeTesterLanguage.Current;
		return result switch
		{
			NatType.Unknown => Empty,
			NatType.UnsupportedServer => Unsupported,
			NatType.UdpBlocked => new("UDP Blocked", language.BindingFailedDescription),
			NatType.OpenInternet => new("Open Internet", language.LegacyDescription),
			NatType.SymmetricUdpFirewall => new("Symmetric UDP Firewall", language.LegacyDescription),
			NatType.FullCone => new("Full Cone", language.LegacyDescription),
			NatType.RestrictedCone => new("Restricted Cone", language.LegacyDescription),
			NatType.PortRestrictedCone => new("Port-Restricted Cone", language.LegacyDescription),
			NatType.Symmetric => new("Symmetric", language.LegacyDescription)
		};
	}
}
