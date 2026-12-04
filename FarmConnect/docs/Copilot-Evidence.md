# GitHub Copilot evidence (M4)

Fill this in **while you really use Copilot**. Save screenshots in `docs/copilot/`. Write only what actually happened.
`BaselineTests.cs` was not written by Copilot, so do not present it as Copilot output.

## A. Unit test generation
Open `Services/Ai/MarketAnalyzer.cs` and `Services/Ai/MarketRecommendationService.cs`, then in Copilot Chat:

> #file:MarketAnalyzer.cs #file:MarketRecommendationService.cs Write xUnit tests in FarmConnect.Tests/CopilotGeneratedTests.cs for: trend calculation edge cases, market ranking including the close-call rule, quantity and location validation using a fake IMarketDataSource, and invalid or missing price data. Do not change production code.

- Screenshot: `docs/copilot/a-tests.png`
- Tests generated: ___  passed first time: ___  fixed by me: ___
- What was wrong and how I checked the expected values by hand: ___

## B. Refactoring (a real duplication in this project)
The route-matching rule exists twice: `Covers` in `Services/LogisticsAndCache.cs` and in `Services/Ai/MarketAnalyzer.cs`.

> The route coverage rule is duplicated in LogisticsService and MarketAnalyzer. Move it into one static class RouteRules, use it in both places, keep behaviour identical, and suggest tests that prove nothing changed.

- Before: `docs/copilot/b-before.png`  After: `docs/copilot/b-after.png`
- How I verified (`dotnet test`, then placed one order and checked its booking): ___

## C. Debugging (use a real error you meet during M4)
> I get this error: <paste the full message>. #file:<the file> Explain the root cause before suggesting a fix, and tell me how to verify it.

- Error: ___
- Root cause: ___
- Fix and how I verified it: ___
- Screenshot: `docs/copilot/c-debug.png`

## D. Documentation
> #file:MarketAnalysisController.cs Write API documentation for these endpoints: request, response, status codes, authentication and one curl example. Use only what the code does.

Save the reviewed result as `docs/API.md`.
- Screenshot: `docs/copilot/d-docs.png`
- Corrections I made: ___

## How I reviewed Copilot output
- [ ] Read every line before accepting
- [ ] `dotnet build` and `dotnet test` pass
- [ ] Checked sample calculations by hand
- [ ] No keys or passwords in prompts or screenshots
