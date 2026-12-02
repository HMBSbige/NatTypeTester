using StunEnums = STUN.Enums;

namespace NatTypeTester.Infrastructure.Stun;

// 枚举按名字逐个映射而不强转：任一边增删成员时，强转会悄悄错位
internal static class StunMapping
{
	extension(ClassicStunResult result)
	{
		public ClassicNatResult ToClassicNatResult()
		{
			return new ClassicNatResult
			{
				NatType = result.NatType.ToNatType(),
				PublicEndPoint = result.PublicEndPoint,
				LocalEndPoint = result.LocalEndPoint
			};
		}
	}

	extension(StunResult5389 result)
	{
		public NatBehaviorResult ToNatBehaviorResult()
		{
			return new NatBehaviorResult
			{
				BindingTestResult = result.BindingTestResult.ToBindingTestResult(),
				MappingBehavior = result.MappingBehavior.ToMappingBehavior(),
				FilteringBehavior = result.FilteringBehavior.ToFilteringBehavior(),
				PublicEndPoint = result.PublicEndPoint,
				LocalEndPoint = result.LocalEndPoint
			};
		}
	}

	extension(IProgress<ClassicNatResult>? progress)
	{
		public IProgress<ClassicStunResult>? ToStunProgress()
		{
			return progress is null ? null : new MappingProgress<ClassicStunResult, ClassicNatResult>(progress, static result => result.ToClassicNatResult());
		}
	}

	extension(IProgress<NatBehaviorResult>? progress)
	{
		public IProgress<StunResult5389>? ToStunProgress()
		{
			return progress is null ? null : new MappingProgress<StunResult5389, NatBehaviorResult>(progress, static result => result.ToNatBehaviorResult());
		}
	}

	extension(StunEnums.NatType natType)
	{
		private NatType ToNatType()
		{
			return natType switch
			{
				StunEnums.NatType.Unknown => NatType.Unknown,
				StunEnums.NatType.UnsupportedServer => NatType.UnsupportedServer,
				StunEnums.NatType.UdpBlocked => NatType.UdpBlocked,
				StunEnums.NatType.OpenInternet => NatType.OpenInternet,
				StunEnums.NatType.SymmetricUdpFirewall => NatType.SymmetricUdpFirewall,
				StunEnums.NatType.FullCone => NatType.FullCone,
				StunEnums.NatType.RestrictedCone => NatType.RestrictedCone,
				StunEnums.NatType.PortRestrictedCone => NatType.PortRestrictedCone,
				StunEnums.NatType.Symmetric => NatType.Symmetric
			};
		}
	}

	extension(StunEnums.BindingTestResult bindingTestResult)
	{
		private BindingTestResult ToBindingTestResult()
		{
			return bindingTestResult switch
			{
				StunEnums.BindingTestResult.Unknown => BindingTestResult.Unknown,
				StunEnums.BindingTestResult.UnsupportedServer => BindingTestResult.UnsupportedServer,
				StunEnums.BindingTestResult.Success => BindingTestResult.Success,
				StunEnums.BindingTestResult.Fail => BindingTestResult.Fail
			};
		}
	}

	extension(StunEnums.MappingBehavior mappingBehavior)
	{
		private MappingBehavior ToMappingBehavior()
		{
			return mappingBehavior switch
			{
				StunEnums.MappingBehavior.Unknown => MappingBehavior.Unknown,
				StunEnums.MappingBehavior.UnsupportedServer => MappingBehavior.UnsupportedServer,
				StunEnums.MappingBehavior.Direct => MappingBehavior.Direct,
				StunEnums.MappingBehavior.EndpointIndependent => MappingBehavior.EndpointIndependent,
				StunEnums.MappingBehavior.AddressDependent => MappingBehavior.AddressDependent,
				StunEnums.MappingBehavior.AddressAndPortDependent => MappingBehavior.AddressAndPortDependent,
				StunEnums.MappingBehavior.Fail => MappingBehavior.Fail
			};
		}
	}

	extension(StunEnums.FilteringBehavior filteringBehavior)
	{
		private FilteringBehavior ToFilteringBehavior()
		{
			return filteringBehavior switch
			{
				StunEnums.FilteringBehavior.Unknown => FilteringBehavior.Unknown,
				StunEnums.FilteringBehavior.UnsupportedServer => FilteringBehavior.UnsupportedServer,
				StunEnums.FilteringBehavior.EndpointIndependent => FilteringBehavior.EndpointIndependent,
				StunEnums.FilteringBehavior.AddressDependent => FilteringBehavior.AddressDependent,
				StunEnums.FilteringBehavior.AddressAndPortDependent => FilteringBehavior.AddressAndPortDependent,
				StunEnums.FilteringBehavior.None => FilteringBehavior.None
			};
		}
	}

	// 同步转发：调用方的 Progress<T> 已经负责切回它的同步上下文，再包一层 Progress<T> 会多排队一次
	private sealed class MappingProgress<TSource, TResult>(IProgress<TResult> inner, Func<TSource, TResult> map) : IProgress<TSource>
	{
		public void Report(TSource value)
		{
			inner.Report(map(value));
		}
	}
}
