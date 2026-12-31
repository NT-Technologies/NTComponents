# Test Project Guidelines

These instructions apply to work under `Tests/*`.

## Test Projects

A test's kind decides its project.

| Project | Holds |
| --- | --- |
| `NTComponents.Tests` | Unit and bUnit tests for `NTComponents`, `NTComponents.AspNetCore`, `NTComponents.Extensions`, and the documentation site, on net10.0 and net11.0. Its `wwwroot/` holds Jest tests for the shared JavaScript |
| `NTComponents.Analyzers.Tests` | Analyzer and code-fix tests |
| `NTComponents.MCP.Tests` | Unit tests for the MCP server |
| `NTComponents.IntegrationTests`, `NTComponents.MCP.IntegrationTests` | Hosted tests over a real ASP.NET Core pipeline, and Playwright browser tests |
| `NTComponents.PropertyTests` | CsCheck property and model-based tests for every package |
| `NTComponents.FuzzTests` | SharpFuzz targets for every package. A console app, not an xUnit project, run on a schedule |
| `AotCompatibility.TestApp` | The trimming and Native AOT validation host. A published app, not a test project |

- Jest tests for a component's own module live beside it, in `NTComponents/<Feature>/__tests__/`.
- `Tests/Directory.Build.props` gives every project whose name ends in `Tests`, except `.FuzzTests`, the xUnit packages. Package versions go in the root `Directory.Packages.props`.
- `Submodules/NTComponents.Charts/` is a separate repository with its own `Tests/AGENTS.md`. Test chart code there.
- No production package references a test package.

## Frameworks & Libraries

Use a library when the test needs its capability. Do not introduce mocks, generated data, or helpers when direct setup is clearer.

- **Runner:** `xUnit.v3` on Microsoft Testing Platform, which `global.json` selects. Filter with its options, for example `--filter-class 'NTComponents.Tests.Grid.*'`.
- **Blazor components:** `bUnit`.
- **Browser tests:** Playwright.
- **JavaScript modules:** Jest, with `fast-check` for property tests.
- **Doubles:** `NSubstitute`. Prefer real collaborators when they are simple, deterministic, and isolated.
- **Test data:** `AutoFixture` for generic input the behavior does not depend on. Use explicit values when they affect the behavior.
- **Assertions:** `AwesomeAssertions`.
- **Property tests:** `CsCheck`, called inside ordinary xUnit tests.
- **Coverage-guided fuzzing:** `SharpFuzz` with the libFuzzer engine.

## Property And Fuzz Testing

Whenever you write tests, look for a property or fuzz check to add, and add it where it makes sense:

- **A property test (CsCheck)** wherever a rule holds over a range of inputs, not only for the examples: an invariant, a round trip (format then parse, write a URL then read it), agreement with a simpler exact reference (for example, sorting and paging against plain LINQ), or "valid input succeeds, invalid input fails as documented".
- **A fuzz target (SharpFuzz)** wherever our code parses text or bytes from outside the process.
- Skip it when no rule can be stated beyond the examples. A property that only repeats the example tests with random values, or recomputes the result the way the implementation does, proves nothing more.

Property and fuzz tests follow Test Style & Quality like every other test: each tests one isolated piece of code and proves a stated claim about it.

### Property tests (CsCheck), in `NTComponents.PropertyTests`

- Good candidates are query-string and URL state, sorting and paging, page and index clamping, date and range rules, numeric parsing and formatting, and state machines such as wizard steps or tab selection.
- Build generators from `Gen` that produce only inputs satisfying the rule's preconditions. Do not filter heavily after generating, because CsCheck then gives up before reaching the case that fails.
- Make the interesting cases likely: few distinct values for ties, boundaries beside ordinary values, and non-ASCII text where text is accepted.
- Assert inside the `Sample` callback with AwesomeAssertions, so a failure shrinks to a minimal input.
- CsCheck runs the callback on several threads at once. Share only immutable data with it, and create anything mutable, such as a `BunitContext`, inside the callback for each input.
- Prefer the plain C# behind a component to rendering it. Render inside a property when the claim is about the rendered result or the logic is private to the component. `Support/BoundField.cs` renders a form component bound to a value.
- Every form input that parses text has a round-trip property: what it displays, typed back in, gives the same value. Run it with `Cultures.Any` when the component formats or parses, because separators, signs, and digits differ between cultures.
- When a property finds a bug that the change does not fix, narrow the passing property to the inputs that work, and state the full claim in a second property with `Skip = "Bug: ..."`, naming a concrete input and its wrong result. Add that input as an example test with the same skip to the unit test project that owns the code, so the bug is also written down where a reader of the component looks. Enable both once and see them fail before you skip them. Fixing the bug removes both skips.
- After an event, assert on what the component then shows, not only on the bound value: bUnit can swallow an exception that the render after an event throws.
- Use `SampleModelBased` against a small in-test model for a state machine, and `SampleConcurrent` for in-process thread safety.
- Keep CsCheck's default iteration count, so the suite stays fast. Only a property whose every case is slow, such as one that compiles code, sets a lower `iter:`, with a comment that says why.
- When CsCheck reports a failing seed, fix the bug and keep the seed as a regression case in the same test (the `seed:` parameter), with a comment naming the bug.
- These tests run on every pull request (`build-template.yml`).

### JavaScript property tests (fast-check), in Jest

- The rules above hold for scripts too. Good candidates are Markdown and HTML conversion, sanitizing, masks and separators in text inputs, and date and color arithmetic.
- Name the file `[Subject].property.test.js` and keep it beside the module's other Jest tests. Mark a known bug with `test.skip('Bug: ...')`.
- When a component parses the same text in C# and in its script, such as the currency input and the phone mask, both sides have a property.
- There is no separate JavaScript fuzzer. A property over any string takes its place. A check for a hang may compare the time taken with a generous limit.
- `fc.assert` returns a promise, so await it. Otherwise a failure does not fail the test.

### Fuzz targets (SharpFuzz), in `NTComponents.FuzzTests`, on a schedule

- Every path in our code that parses text or bytes from outside the process has a target: query strings (`NTItemsProviderRequest.BindAsync`, the URL state of `NTDataGrid`), uploaded files (`MaterialThemeCssConverter` in the documentation site), MCP server input (`NTComponentsCatalog.SearchPage`), and any new parser for posted form values, stored JSON, or uploaded content.
- Text typed or posted into a form input also comes from outside. Give an input a target when it has parsing of its own, such as `NTInputCurrency` and the phone mask of `NTInputText`, but not when it only calls a framework parser. `Support/RenderedInput.cs` renders the input once, and a derived class calls its protected parser for each input, because rendering every time is too slow.
- A target asserts that the code returns a result or fails in the one documented way, such as `CatalogValidationException`. Any other exception, hang, or crash is a finding.
- Fuzz our code, not the libraries it calls: only NTComponents assemblies are instrumented, and System.Text.Json and other framework libraries are not targets of their own.
- To add a target, write a static method in a `.FuzzTests.cs` file, name it in the `targets` map in `Program.cs`, and put valid sample inputs in `Corpus/<target>/`. Add the names, separators, and values it reads to `fuzz.dict`, so mutated inputs get past the parser and into our code.
- Run the targets with `dotnet run Tests/fuzz.cs -- [options]`, on Windows or Linux. It publishes the project, instruments it, and fuzzes every target at once, each in its own libFuzzer process with a new random seed.
  - `--runs N` inputs per target (100000 by default), or `--seconds S` per target, which wins when both are given.
  - `--seed N` repeats a run, and `--loop` repeats until stopped.
- It needs `sharpfuzz` and `libfuzzer-dotnet` on the PATH, and prints how to install either one when it is missing. It also needs the compiled JavaScript and CSS (`npm run build:ts`).
- An input that runs longer than 10 seconds is a hang, reported like a crash. The first target to crash or hang stops the others. Its inputs and log are kept in `artifacts/fuzz/<target>/<time>-seed<seed>/` (`FUZZ_DIR` changes the root). Nothing else is left behind, so each run starts from the seed corpus.
- `fuzz.yml` runs the targets nightly and on demand, not on pull requests, and uploads any findings.
- Every crash input becomes a regression test in the owning package's unit test project before the fix lands.

## Test Style & Quality

- Follow Arrange, Act, Assert, with a comment for each phase.
- Each test tests one isolated piece of code and proves something about it: it states the claim it checks, asserts that claim exactly, and fails when the code breaks it. A test that would pass whatever the code does proves nothing; fix it or remove it.
- When a test's power is in doubt, especially with generated inputs, break the code once (a mutation) and confirm the test fails.
- Each test has one reason to fail. Several assertions are fine when they jointly prove the same observable outcome.
- Keep each test readable on its own: its Arrange, Act, and Assert show what is set up, what is called, and what is checked. Repeated setup is fine; do not extract a helper only to remove repetition.
- Extract a helper only for machinery the test does not care about the details of, such as host setup or a render harness. Name it for exactly what it does, pass in every value the test depends on, keep the Act call in the test, and return what the test asserts on instead of asserting inside the helper.
- Use the test class constructor only for small, immutable shared setup. Use `IAsyncLifetime` for asynchronous lifecycle work and `IDisposable` or `IAsyncDisposable` for teardown.
- Name test methods `[State]_[ExpectedBehavior]`, for example `WithOvertime_ReturnsCorrectAmount`.
- Keep mock verifications explicit and minimal. Verify business intent, not implementation details.
- Assert a failure by its type and its data, such as `CatalogValidationException.ParameterName`, not by message text, unless the message is the contract.

### Replacing Example Tests

- After adding a property, look for example tests it makes redundant. Delete one only when every bug it catches is also caught by a test that stays: break the code the examples cover in several ways, and compare which tests fail for each.
- Keep an example that pins something the property does not state: exact displayed text, an error message, a callback, a null or empty case, or a documented contract. Keep one simple example of the main case, so a reader sees a concrete input and result.
- A skipped property replaces nothing.

### Isolation

- Every test passes alone, in any order, and in parallel with the others. Arrange every prerequisite within the test or its setup; never rely on another test to create data, warm a cache, or clean up.
- Restore process-wide state (environment variables, culture, static caches, event subscriptions) in guaranteed teardown or `finally` blocks.
- Do not use test ordering or blanket serialization to hide dependencies. Keep xUnit collection parallelism enabled. A narrow collection is allowed only for state or infrastructure that cannot be isolated, as the `Playwright E2E` collection does for the browser tests.
- Never assert on the wall clock. Pass fixed dates, or a `TimeProvider` double where the code accepts one.

## File Organization

1. Put a test file in the feature folder that matches the production file's folder (`Grid/`, `Virtualization/`). Add a folder for the class or component when it needs several test files.
2. Create a separate file for each method, behavior, or component surface when that improves navigation. Keep small, cohesive surfaces together.
3. End the file name with the test's kind, and the class name with the matching suffix:

| Kind | File | Class |
| --- | --- | --- |
| Unit, bUnit | `[Subject].Tests.cs` | `[Subject]_Tests` |
| Integration, Playwright | `[Subject].IntegrationTests.cs` | `[Subject]_IntegrationTests` |
| Property | `[Subject].PropertyTests.cs` | `[Subject]_PropertyTests` |
| Fuzz | `[Subject].FuzzTests.cs` | `[Subject]_FuzzTests` |
| Jest | `[Subject].test.js` | |
| Jest, property | `[Subject].property.test.js` | |

4. Match each namespace to the project's root namespace plus its folder path.

## Blazor Component Tests

- Every new or meaningfully changed observable component behavior has bUnit coverage.
- Assert rendered behavior, accessible text, roles, labels, and callback effects, not brittle markup details.
- Register injected dependencies explicitly and keep component setup readable. Substitute only the dependencies that must be isolated.
- Cover the render modes a behavior depends on. Static SSR and interactive rendering often differ, so set `RendererInfo` in the test.
- When component structure or usage is unclear, read the existing tests and match the local pattern before adding helpers.

## Integration & Browser Tests

- A test that starts a host or a browser lives in an `.IntegrationTests` project, so unit-test runs need neither.
- Use Page Objects when interactions or selectors recur or a workflow is complex. Keep assertions in the test so the behavior being proved stays visible.
- Prefer user-facing locators such as `GetByRole`, `GetByText`, and `GetByLabel` over CSS or XPath selectors.
- Rely on Playwright auto-waiting. Never use `Thread.Sleep`.
- `NTComponents.IntegrationTests/README.md` explains how to run each browser engine.

## Coverage & Bug Reporting

- CI requires 90% branch coverage across the packages. Target critical paths, edge cases, and error handling, not the number.
- Do not test a type that only holds data. Test the code that builds or reads it. A data type stays tested where a mistake in it could break a contract, such as a default value or a JSON name.
- Add or update tests in the same change that alters observable behavior or a contract.
- If a bug is found while writing tests, report its reproduction, impact, and likely fix. Add a regression test when it is within scope, and do not silently expand production changes beyond the requested work.

## Validation

- Unit and property tests are fast and isolated, with no external dependencies.
- Run focused filters while iterating. Before finishing, run `dotnet test --project <path> -c Release` on the affected unit test project and on `NTComponents.PropertyTests`, the matching `.IntegrationTests` project when hosted or browser behavior changed, and `npm test` when JavaScript changed.
- After adding or changing a fuzz target or the parser it covers, run `dotnet run Tests/fuzz.cs -- --seconds 60`.
- If a validation command cannot be run, say so in the final response.

## General Rules

- Never commit secrets or environment-specific configuration. Use environment variables or secure storage.
