using NatTypeTester.Application;
using NatTypeTester.Infrastructure;

Option<string> serverOption = new("--server", "-s")
{
	Required = true,
	Recursive = true,
	Description = NatTypeTesterLanguage.Current.StunServer
};
Option<string?> localOption = new("--local", "-l")
{
	Recursive = true,
	Description = NatTypeTesterLanguage.Current.LocalEnd
};
Option<string?> proxyOption = new("--proxy")
{
	Recursive = true,
	Description = NatTypeTesterLanguage.Current.SOCKS5Proxy
};
Option<string?> proxyUserOption = new("--proxy-user")
{
	Recursive = true,
	Description = NatTypeTesterLanguage.Current.ProxyUsername
};
Option<string?> proxyPasswordOption = new("--proxy-password")
{
	Recursive = true,
	Description = NatTypeTesterLanguage.Current.ProxyPassword
};

Option<bool> skipCertOption = new("--skip-cert")
{
	Description = NatTypeTesterLanguage.Current.SkipCertificateValidation
};
Option<TransportType> transportOption = new("--transport", "-t")
{
	Description = NatTypeTesterLanguage.Current.Transport,
	DefaultValueFactory = static _ => TransportType.Udp
};
transportOption.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, Enum.GetNames<TransportType>());

Option<StunTestType> testTypeOption = new("--test-type")
{
	Description = NatTypeTesterLanguage.Current.TestType,
	DefaultValueFactory = static _ => StunTestType.Combining
};
testTypeOption.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, Enum.GetNames<StunTestType>());

Command rfc3489Command = new("rfc3489", NatTypeTesterLanguage.Current.RFC3489Description);

rfc3489Command.SetAction
((result, cancellationToken) =>
	{
		StunTestInput input = BuildStunTestInput(result);

		return RunTestAsync<IRfc3489AppService, ClassicNatResult>
		(
			[
				new(NatTypeTesterLanguage.Current.NatType, static value => value.NatType, "cyan"),
				new(NatTypeTesterLanguage.Current.PublicEnd, static value => value.PublicEndPoint, "green"),
				new(NatTypeTesterLanguage.Current.LocalEnd, static value => value.LocalEndPoint, "yellow")
			],
			(service, progress) => service.TestAsync(input, progress, cancellationToken),
			cancellationToken
		);
	}
);

Command rfc5780Command = new("rfc5780", NatTypeTesterLanguage.Current.RFC5780Description)
{
	skipCertOption,
	transportOption,
	testTypeOption
};

rfc5780Command.SetAction
((result, cancellationToken) =>
	{
		StunTestInput input = BuildStunTestInput(result);
		TransportType transport = result.GetValue(transportOption);
		StunTestType testType = result.GetValue(testTypeOption);

		List<ResultRow<NatBehaviorResult>> rows = [];

		if (testType is StunTestType.Combining or StunTestType.Binding)
		{
			rows.Add(new ResultRow<NatBehaviorResult>(NatTypeTesterLanguage.Current.BindingTest, static value => value.BindingTestResult, "cyan"));
		}

		if (testType is StunTestType.Combining or StunTestType.Mapping)
		{
			rows.Add(new ResultRow<NatBehaviorResult>(NatTypeTesterLanguage.Current.MappingBehavior, static value => value.MappingBehavior, "magenta"));
		}

		if (testType is StunTestType.Filtering or StunTestType.Combining && transport.SupportsFilteringTest)
		{
			rows.Add(new ResultRow<NatBehaviorResult>(NatTypeTesterLanguage.Current.FilteringBehavior, static value => value.FilteringBehavior, "blue"));
		}

		rows.Add(new ResultRow<NatBehaviorResult>(NatTypeTesterLanguage.Current.PublicEnd, static value => value.PublicEndPoint, "green"));
		rows.Add(new ResultRow<NatBehaviorResult>(NatTypeTesterLanguage.Current.LocalEnd, static value => value.LocalEndPoint, "yellow"));

		return RunTestAsync<IRfc5780AppService, NatBehaviorResult>(rows, (service, progress) => service.TestAsync(input, transport, testType, progress, cancellationToken), cancellationToken);
	}
);

RootCommand rootCommand = new(NatTypeTesterLanguage.Current.AppDescription)
{
	serverOption,
	localOption,
	proxyOption,
	proxyUserOption,
	proxyPasswordOption,
	rfc3489Command,
	rfc5780Command
};

try
{
	// Report action failures here: the default handler prints the full stack trace and says nothing on cancellation
	return await rootCommand.Parse(args).InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false });
}
catch (Exception ex)
{
	AnsiConsole.MarkupLineInterpolated(CultureInfo.CurrentCulture, $"[red]{NatTypeTesterLanguage.Current.Error}:[/] {ex.Message}");
	return 1;
}

static async Task<int> RunTestAsync<TService, TResult>(IReadOnlyList<ResultRow<TResult>> rows, Func<TService, IProgress<TResult>?, Task<TResult>> test, CancellationToken cancellationToken) where TService : notnull
{
	await using ServiceProvider serviceProvider = new ServiceCollection()
		.AddInfrastructure()
		.AddApplication()
		.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
	TService service = serviceProvider.GetRequiredService<TService>();

	Table table = new Table()
		.Border(TableBorder.Rounded)
		.AddColumn($"[bold]{NatTypeTesterLanguage.Current.Property.ToString().EscapeMarkup()}[/]")
		.AddColumn($"[bold]{NatTypeTesterLanguage.Current.Value.ToString().EscapeMarkup()}[/]");

	foreach (ResultRow<TResult> row in rows)
	{
		table.AddRow(row.Property.EscapeMarkup(), string.Empty);
	}

	try
	{
		// Live redraws by moving the cursor, which fails when the output is redirected, so write the final table once instead
		if (!AnsiConsole.Profile.Out.IsTerminal)
		{
			Fill(await test(service, null));
			AnsiConsole.Write(table);
			return 0;
		}

		table.Caption(NatTypeTesterLanguage.Current.Testing);

		await AnsiConsole.Live(table).StartAsync
		(async context =>
			{
				try
				{
					Show(await test(service, new SynchronousProgress<TResult>(Show)));
				}
				finally
				{
					table.Caption = null;
					context.Refresh();
				}

				void Show(TResult result)
				{
					Fill(result);
					context.Refresh();
				}
			}
		);
	}
	catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
	{
		AnsiConsole.MarkupLineInterpolated(CultureInfo.CurrentCulture, $"[yellow]{NatTypeTesterLanguage.Current.Cancelled}[/]");
		// 128 + SIGINT, the exit code shells use for an interrupted command
		return 130;
	}

	return 0;

	void Fill(TResult result)
	{
		for (int index = 0; index < rows.Count; index++)
		{
			ResultRow<TResult> row = rows[index];
			table.UpdateCell(index, 1, $"[{row.Color}]{row.Value(result)?.ToString()?.EscapeMarkup() ?? string.Empty}[/]");
		}
	}
}

StunTestInput BuildStunTestInput(ParseResult result)
{
	string server = result.GetRequiredValue(serverOption);
	string? proxy = result.GetValue(proxyOption);

	return new StunTestInput
	{
		StunServer = server,
		LocalEndPoint = result.GetValue(localOption),
		Proxy = new ProxyOptions
		{
			Type = proxy is not null ? ProxyType.Socks5 : ProxyType.Plain,
			Server = proxy,
			UserName = result.GetValue(proxyUserOption),
			Password = result.GetValue(proxyPasswordOption)
		},
		SkipCertificateValidation = result.GetValue(skipCertOption)
	};
}

internal sealed record ResultRow<TResult>(string Property, Func<TResult, object?> Value, string Color);

// Progress<T> posts each report to the thread pool when there is no synchronization context, so reports could run concurrently and out of order
internal sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
{
	public void Report(T value)
	{
		report(value);
	}
}
