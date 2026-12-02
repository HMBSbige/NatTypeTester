using System.Net.NetworkInformation;

namespace NatTypeTester.Infrastructure.Network;

internal sealed class NetworkInterfaceAddressProbe : ILocalAddressProbe
{
	private static readonly IPNetwork IPv4LinkLocal = IPNetwork.Parse("169.254.0.0/16");

	public IReadOnlyList<IPAddress> GetAddresses()
	{
		try
		{
			return
			[
				.. NetworkInterface.GetAllNetworkInterfaces()
					.Where(static networkInterface => networkInterface.OperationalStatus is OperationalStatus.Up)
					.SelectMany(static networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
					.Select(static address => address.Address)
					.Where(IsUsable)
			];
		}
		catch (Exception exception) when (exception is NetworkInformationException or PlatformNotSupportedException)
		{
			return [];
		}
	}

	private static bool IsUsable(IPAddress address)
	{
		return !IPAddress.IsLoopback(address) && address.AddressFamily switch
		{
			AddressFamily.InterNetwork => !IPv4LinkLocal.Contains(address),
			AddressFamily.InterNetworkV6 => !address.IsIPv6LinkLocal,
			_ => false
		};
	}
}
