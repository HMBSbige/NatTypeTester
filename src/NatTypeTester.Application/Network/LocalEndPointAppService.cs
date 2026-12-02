namespace NatTypeTester.Application.Network;

internal sealed class LocalEndPointAppService(ILocalAddressProbe addressProbe) : ILocalEndPointService
{
	// IPv4 排在 IPv6 前面，同族内按字节序
	private static readonly Comparer<IPAddress> AddressComparer = Comparer<IPAddress>.Create(static (x, y) =>
	{
		int byFamily = FamilyRank(x).CompareTo(FamilyRank(y));

		if (byFamily is not 0)
		{
			return byFamily;
		}

		Span<byte> xBytes = stackalloc byte[16];
		Span<byte> yBytes = stackalloc byte[16];
		x.TryWriteBytes(xBytes, out int xLength);
		y.TryWriteBytes(yBytes, out int yLength);

		return xBytes.Slice(0, xLength).SequenceCompareTo(yBytes.Slice(0, yLength));
	});

	public IReadOnlyList<string> GetLocalEndPoints()
	{
		return
		[
			ToEndPointString(IPAddress.Any),
			ToEndPointString(IPAddress.IPv6Any),
			.. addressProbe.GetAddresses().Distinct().Order(AddressComparer).Select(ToEndPointString)
		];
	}

	private static int FamilyRank(IPAddress address)
	{
		return address.AddressFamily is AddressFamily.InterNetwork ? 0 : 1;
	}

	private static string ToEndPointString(IPAddress address)
	{
		return new IPEndPoint(address, IPEndPoint.MinPort).ToString();
	}
}
