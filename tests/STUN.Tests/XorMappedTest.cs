using STUN.Messages.StunAttributeValues;

namespace STUN.Tests;

public sealed class XorMappedTest
{
	/// <summary>
	/// https://datatracker.ietf.org/doc/html/rfc5769
	/// </summary>
	[Test]
	[Arguments("192.0.2.1:32853", "0001A147E112A643")]
	[Arguments("[2001:db8:1234:5678:11:2233:4455:6677]:32853", "0002A1470113A9FAA5D3F179BC25F4B5BED2B9D9")]
	public async Task TestXorMapped(string endPoint, string encoded)
	{
		IPEndPoint expected = IPEndPoint.Parse(endPoint);
		XorMappedAddressStunAttributeValue value = new(expected, RawStunMessage.MagicCookieAndTransactionId);
		// Room for the longest value, an IPv6 address, so that a wrong length shows up in the comparison
		byte[] buffer = new byte[4 + 16];

		int length = value.WriteTo(buffer);

		using (Assert.Multiple())
		{
			await Assert.That(Convert.ToHexString(buffer, 0, length)).IsEqualTo(encoded);
			await Assert.That(XorMappedAddressStunAttributeValue.TryParse(Convert.FromHexString(encoded), RawStunMessage.MagicCookieAndTransactionId, out XorMappedAddressStunAttributeValue? parsed)).IsTrue();
			await Assert.That(parsed?.EndPoint).IsEqualTo(expected);
		}
	}
}
