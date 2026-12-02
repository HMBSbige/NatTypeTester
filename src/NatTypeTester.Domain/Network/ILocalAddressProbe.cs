namespace NatTypeTester.Domain.Network;

public interface ILocalAddressProbe
{
	// 已启用网卡上可作为本地绑定地址的单播地址，不含回环和链路本地地址；读不到网卡时返回空列表
	IReadOnlyList<IPAddress> GetAddresses();
}
