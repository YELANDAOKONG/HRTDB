# Calibration 2.0.0

The .NET estimator owns all method identifiers, options, validation and diagnostics. Domain continues to carry generic settings. This change adds no storage or protocol requirement. Rebuild callers of HormoneEstimator.Run for its optional cancellation token. Existing Amplitude and AmplitudeAndAbsorption choices keep their shared profile solver. Direct requests default to None. Stored preferences still require an explicit method ID.

```csharp
var request = population with
{
    Calibration = CalibrationMethod.Mipd,
    CalibrationOptions = new()
    {
        Parameters = FitParameters.AmplitudeClearance,
        History = CalibrationHistory.Forward,
        Routes = RouteStrategy.Independent,
        Fallback = FitFallback.Population,
        Mipd = new() { Iterations = 40 },
    },
};
var result = HormoneEstimator.Run(request, doses, reports, cancellationToken);
var point = result.At(instant);
var summary = result.CalibrationAt(instant);
```

Supply a total E2 or total testosterone marker and an explicit baseline in population. For the generic engine use CalibrationMethodId and case-sensitive EstimationSetting names. History, Routes, Fallback and Parameters use TextValue with exact enum names. Numerical options use DecimalValue. Nested names include the method, for example Mipd.Iterations or Mcmc.Seed. Leave Unit unset for these controls. See [the adapter](../HRTDB.Estimation/Core/ConcentrationEngine.cs) for all accepted keys and units. Cancellation belongs to ConcentrationInput or Run.

## Method choices

These are independent experimental implementations inspired by Transmtf personalModel.ts and mipd.ts, Oyama domain/calibration, Kira CalibrationSettings and Featherline PkCalibrationSolver. They have not been validated for clinical decisions or numerical parity with those projects.

| Method | Model and adjustable controls |
| --- | --- |
| Profile | Existing robust profile search for Amplitude or AmplitudeAbsorption, shared routes only |
| Mipd | Bounded coordinate MAP search, Gaussian log priors and Student-t residuals with four degrees of freedom. Iterations limits search passes |
| HybridMipd | MAP followed by OU amplitude residual filtering on the same evidence. Requires amplitude. Iterations and MemoryDays control both stages |
| Ekf | Log-state extended Kalman filter with finite-difference observation gradients and random walk variance controlled by ProcessSdPerDay |
| OuKalman | Amplitude only. MemoryDays controls exponential reversion to population |
| FullBayes | Importance integration over bounded Gaussian log priors. Draws, Seed and DriftSdPerYear control sampling and a shared linear log-amplitude trend anchored at the last collection |
| Mcmc | Two random-walk Metropolis chains. Draws per chain, Warmup, Seed, ProposalSd and MaxEvaluations across all forward refits. Budget excess rejects the request |

Parameters defaults to Amplitude. Other choices are Clearance, Absorption, AmplitudeClearance, AmplitudeAbsorption, ClearanceAbsorption and All. Clearance scales elimination rates at fixed volume. Absorption scales injection depot rates only. MaximumAmplitudeFold, MaximumClearanceFold and MaximumAbsorptionFold bound the multipliers symmetrically in log space. PriorLogSd and LogResidualScale control prior and observation scales.

Shared uses one block. Independent jointly fits separate route blocks against summed concentrations. Isolated requires one route to account for at least IsolationFraction of population exposure and holds other contributions at population values for that observation. Unobserved routes retain population values. SampleClusterHours reduces the weight of nearby samples. MinimumClusters and MinimumAbsorptionClusters govern kinetic evidence. A local sensitivity check rejects redundant effects at population parameters. This numerical screen cannot establish global identifiability.

Retrospective applies the final fit across the curve. Forward refits at each available lab version using collection order, accounting for report, creation, update and review times. It uses the dose and weight snapshot supplied at AsOf. Historical revisions of those inputs require separate snapshots. Forward refits can be expensive. Pass a cancellation token for long runs.

## Reading results

Calibration and AppliedParameters describe the final snapshot. CalibrationAt and AppliedParametersAt select the active fit. At also applies time-dependent decay or drift. For route fits use Calibration.Estimates instead of the shared Amplitude and DepotAbsorption scalars. LabDiagnostics includes residuals at collection and reasons for excluded observations.

FullBayes and Mcmc report equal-tail parameter intervals at CredibleMass and exponentiated posterior log means. These intervals describe parameter uncertainty only. Importance effective sample size below 20, two-chain R-hat above 1.1 or a stuck sampler triggers fallback. These checks are screening heuristics. Fallback selects Amplitude, Population or Reject. A failed posterior can use a simpler amplitude MAP fit. Inspect CalibrationStatus, FallbackReason and Converged before using results.

WithCpaAt accepts a matched CPA result and instant. It reads CpaInteraction from the E2 request unless given an explicit CpaInteractionOptions override. See the [portable settings](../Protocols/GeneralDataProtocol.md#built-in-calibration-200). Both switches default off. ApplyEstradiolAmplitudeToCpa transfers shared amplitude only. ApplyCpaInhibitionToEstradiol scales exogenous E2 using a Hill function of adjusted CPA with MaximumInhibition, HalfMaxNgPerMl and HillExponent. The baseline stays fixed. This optional post-processing uses Transmtf assumptions and does not fit CPA, alter the source runs or feed back into training.
