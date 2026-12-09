using Purview.BuildSdk.Harness;
using Purview.BuildSdk.Infra;

namespace Purview.BuildSdk;

/// <summary>
/// Pins PRASP0001/PRASP0002/PRASP0003: Aspire 17 is the supported line and an AppHost is
/// <c>Microsoft.NET.Sdk</c> plus an <c>Aspire.Hosting.AppHost</c> package reference. An AppHost on the
/// old project SDK, one below the floor, or one the props-time scan could not see is told what to do
/// rather than silently losing the host defaults (Exe, the CA1515 exemption, the shared-reference
/// metadata).
/// </summary>
/// <remarks>
/// Each test invokes the validation target by name, which asks the same questions without building an
/// AppHost - the Aspire packages are not restored in the harness, and the C# AppHost of Aspire 17
/// would also want the Aspire CLI (ASPIRE013).
/// </remarks>
sealed class AspireHostValidationTests
{
	const string CheckTarget = "-t:PurviewValidateAspireHost";

	[Test]
	public async Task HostOnAnAspireLineBelowTheFloor_WarnsWithTheFix(CancellationToken cancellationToken)
	{
		// AspireHostingSDKVersion is the package's own answer to "which Aspire is this AppHost on?".
		using var h = await ProjectHarness.CreateAsync("Acme.AppHost", cancellationToken: cancellationToken);

		var (code, output, errors) = await h.RunMSBuildAsync(
			$"{CheckTarget} -p:AspireHostingSDKVersion=13.6.5",
			cancellationToken
		);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).Contains("warning PRASP0002");
		await Assert.That(output).Contains("13.6.5");
		await Assert.That(output).Contains("17.0.0 or later");
	}

	[Test]
	public async Task HostOnTheSupportedLine_DoesNotWarn(CancellationToken cancellationToken)
	{
		using var h = await ProjectHarness.CreateAsync("Acme.AppHost", cancellationToken: cancellationToken);

		var (code, output, errors) = await h.RunMSBuildAsync(
			$"{CheckTarget} -p:AspireHostingSDKVersion=17.0.1",
			cancellationToken
		);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).DoesNotContain("PRASP");
	}

	[Test]
	public async Task HostThePropsScanCouldNotSee_WarnsAboutTheOptIn(CancellationToken cancellationToken)
	{
		// The package sets IsAspireHost, and it is evaluated after this SDK: a project that declares the
		// reference somewhere the scan cannot read lands here.
		using var h = await ProjectHarness.CreateAsync("Acme.AppHost", cancellationToken: cancellationToken);

		var (code, output, errors) = await h.RunMSBuildAsync($"{CheckTarget} -p:IsAspireHost=true", cancellationToken);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).Contains("warning PRASP0003");
		await Assert.That(output).Contains("IsAspireHostProject=true");
	}

	[Test]
	public async Task DetectedHost_IsNotReportedAsUndetected(CancellationToken cancellationToken)
	{
		using var h = await ProjectHarness.CreateAsync(
			"Acme.AppHost",
			extraItems: """<PackageReference Include="Aspire.Hosting.AppHost" Version="17.0.1" />""",
			cancellationToken: cancellationToken
		);

		var (code, output, errors) = await h.RunMSBuildAsync(
			$"{CheckTarget} -p:IsAspireHost=true -p:AspireHostingSDKVersion=17.0.1",
			cancellationToken
		);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).DoesNotContain("PRASP");
	}

	[Test]
	public async Task ProjectThatIsNotAnAppHost_IsNotChecked(CancellationToken cancellationToken)
	{
		using var h = await ProjectHarness.CreateAsync("Acme.Library", cancellationToken: cancellationToken);

		var (code, output, errors) = await h.RunMSBuildAsync(CheckTarget, cancellationToken);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).DoesNotContain("PRASP");
	}

	[Test]
	public async Task Validation_CanBeTurnedOff(CancellationToken cancellationToken)
	{
		using var h = await ProjectHarness.CreateAsync("Acme.AppHost", cancellationToken: cancellationToken);

		var (code, output, errors) = await h.RunMSBuildAsync(
			$"{CheckTarget} -p:AspireHostingSDKVersion=13.6.5 -p:DisablePurviewAspireHostValidation=true",
			cancellationToken
		);

		await Assert.That(code).IsZero().Because(TestHelpers.GenerateError(output, errors));
		await Assert.That(output).DoesNotContain("PRASP");
	}
}
