using STUN;
using STUN.Client;
using STUN.Enums;
using System.Net;

namespace UnitTest;

public class StunClient3489Test
{
	[Test]
	[SkipOnCI]
	[Retry(2)]
	public async Task QueryAsync(CancellationToken cancellationToken)
	{
		(IPEndPoint server, IPEndPoint local) = await TestEnvironment.ResolveStunEndPointsAsync(TestEnvironment.StunServerHost, StunServer.DefaultPort, cancellationToken);
		await using StunClient3489 client = new(server, local);

		await client.QueryAsync(cancellationToken);

		await Assert.That(client.State.NatType).IsNotEqualTo(NatType.Unknown);
		await Assert.That(client.State.PublicEndPoint).IsNotNull();
	}
}
