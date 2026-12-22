# TESTING.md — Test conventions for Mycelium Bloom

> **When to read this file:** whenever you write or modify a test in `Mycelium.Bloom.Tests/` or `Mycelium.Bloom/Tests/JavaScript/`. It is the authoritative companion to `CLAUDE.md` for everything test-related.

These conventions are carried over from SysML2.NET and Mycelium Fabric, where they were distilled from review feedback, and extended with what the Bloom reviews added for ViewModels, bUnit and JavaScript. Several existing fixtures predate this file; this file wins over any fixture you are looking at.

---

## 1. Framework and layout

- **Framework:** NUnit (`[TestFixture]`, `[Test]`, `[TestCase]`), **bUnit** for components, **Moq** for test doubles, `coverlet` for coverage, `node:test` for JavaScript modules.
- **Layout:** mirror the production namespace: `Mycelium.Bloom/ViewModel/Session/ConnectViewModel.cs` → `Mycelium.Bloom.Tests/ViewModel/Session/ConnectViewModelTestFixture.cs`.
- **Naming:** one `{TypeUnderTest}TestFixture` per production type. No second fixture for the same type.

## 2. What to test: behaviour, never the look

- **Thorough tests go to the logic:** services, ViewModels, extension methods, parsers and mappings. Every rule, both outcomes, every documented failure.
- **Components get the fewest tests that cover their branches:** usually two or three, driven by `[TestCase]` over the states (loading, empty, error, ready, allowed or not). A component test asserts behaviour: a callback invoked, a command executed, a value bound, an enable rule, a conditional section shown, a navigation.
- **Never test:** CSS classes, styles, token names, static text the component merely echoes, markup snapshots, BlazorBlueprint or framework behaviour, guard clauses of a component. Styles per theme are checked later by end-to-end tests.
- Every production change ships with a test. A bug fix adds the regression test first and the test fails without the fix.
- New code reaches **80 percent coverage**, Razor files included. Cover the new lines of modified files too, not only new files.

## 3. Test doubles — MOCK, do not STUB

Same rule as Fabric, not negotiable: create collaborators with **Moq** and assert the interaction. No hand-written class that implements an interface to return canned values, no `NullLogger`, no type named `Stub*`.

- Services that return `ErrorOr` are mocked with **`MockBehavior.Strict`**, so a call the test did not expect fails.
- Async setups use `ReturnsAsync`.
- Never mock a concrete class. Time is `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`); loggers are `FakeLogger<T>`.
- `Verify` calls sit inside the `Assert.EnterMultipleScope()` of the asserts they belong to.
- Test data is built with the SDK POCOs and their relationships (and the SDK methods that keep them consistent), with fictional names (`orbital-systems`, `example.org`) and stable ids. No personal data, no real customer or project names.

## 4. Fixture structure

- Fields are declared without initialisers; mocks, data and the subject are created in `[SetUp]`. No constructor, no `InstancePerTestCase`.
- A fixture that creates something disposable disposes it in `[TearDown]`; an async one is `public async Task TearDown()`.
- No XML docs on fixtures, their tests or their members (`DEVELOPMENT_STANDARDS.md` §5.1).
- No inline comments in tests (`CLAUDE.md`, "Comments").
- A helper used by one test is inlined.

## 5. One test per behaviour, combined where the setup is shared

- **Services and extension methods** follow SysML2.NET: one `[Test]` named `Verify{MethodUnderTest}` packs every scenario (null guard, empty, wrong target, happy path) as an assert ladder.
- **ViewModels and components** test one behaviour per `[Test]`, named `Verify{Behaviour}` in plain words (`VerifyARefusedAddressStaysUnderTheFieldUntilItChanges`), and merge the states of one behaviour into `[TestCase]` rows instead of one test per state.
- Split into separate tests only when a scenario has its own complex setup.
- Every test covers the positive **and** the negative direction.
- Separate arrange, act and assert with blank lines; re-run the member under test after each arrange step of a ladder.

## 6. Assertions

- `Assert.That(...)` only; never `Assert.Throws`, `IsTrue`, `AreEqual`, `IsNull`.
- `using (Assert.EnterMultipleScope())` around **two or more consecutive** asserts, never around one.
- `Throws.TypeOf<ArgumentNullException>()` without the parameter name.
- `Has.Count.EqualTo(n)` / `Has.Length`, indexers over `First()` / `Last()`, `Is.SameAs` for POCO identity, `Is.EquivalentTo([...])` when order does not matter, collection expressions everywhere.
- A constant array used more than once goes to a `private static readonly` field (S3878, CA1861).
- Compare `ErrorOr` results by error code and type, not by error instance.

## 7. ViewModel tests

- A ViewModel is tested **without bUnit**: construct it in `[SetUp]` with mocked services and drive it through its properties and commands (`await viewModel.Connect.Execute().ToTask()`).
- Assert the state after each command: `IsBusy` (before, during and after), `Errors`, `CanX`, the rows, the navigation target.
- Cover `ThrownExceptions`: an unexpected failure leaves the ViewModel idle and coherent.
- No `NavigationManager`, `BunitContext` or JS runtime in a ViewModel test.
- Dispose the ViewModel in `[TearDown]`.

## 8. Component tests (bUnit)

- The fixture holds `private BunitContext context;`, created in `[SetUp]` and disposed with `await this.context.DisposeAsync()` in an async `[TearDown]`. Never inherit `BunitContext`.
- Register the component's ViewModel as a mock: `this.context.Services.AddSingleton(viewModel.Object)`; for a factory-built ViewModel register the `Func<TViewModel>`. Mock the ViewModel, not the services behind it.
- Use bUnit's own `NavigationManager` and the shared setup in `Common/` (`BlueprintTestSetup`); never a hand-written navigation stub.
- Find elements by **component type, role, `href` or text**, never by a `.mb-*` CSS class.
- Portal content (menus, dialogs): one click per case, re-find elements after each render, wait with `WaitForAssertionAsync`.

## 9. JavaScript tests

- Every `Components/**/*.razor.js` module has its cases in `Mycelium.Bloom/Tests/JavaScript/InteropModules.test.js`, run by `node:test` with faked browser globals (`jsdom`).
- Cover both branches of every guard (element missing, storage unavailable).
- `npm run test:coverage` enforces 80 percent of lines; `npm run test:coverage:sonar` produces the report CI imports.

## 10. Determinism

- Never depend on the clock, the culture or enumeration order: `FakeTimeProvider`, `StringComparison.Ordinal`, explicit sort before comparing.
- No `Task.Delay` or sleep to wait for a render; use `WaitForAssertionAsync` or the command's completion.

## 11. Anti-pattern checklist

- ❌ A hand-written stub, `NullLogger`, `Mock<TimeProvider>` or a mock of a concrete class.
- ❌ A component test that asserts a CSS class, a style, a token or echoed static text.
- ❌ One test per state instead of `[TestCase]` rows.
- ❌ A ViewModel test that needs bUnit or a `NavigationManager`.
- ❌ Inheriting `BunitContext`, field initialisers, a constructor in a fixture.
- ❌ Legacy NUnit asserts, a scope around one assert, `First()` where an indexer works.
- ❌ A JS module without its test cases.
- ❌ A test that still passes when the fix it guards is removed.

## 12. Reference fixtures

- `Mycelium.Bloom.Tests/ViewModel/Session/ConnectViewModelTestFixture.cs` — ViewModel without bUnit, strict `ErrorOr` mock, `IsBusy` during a command, `[TestCase]` over refused addresses, `ThrownExceptions`.
- `Mycelium.Bloom.Tests/ViewModel/Session/ServerSessionGateViewModelTestFixture.cs` — a deciding component's ViewModel tested on its own.
- `Mycelium.Bloom.Tests/Components/Pages/ServerConnectionTestFixture.cs` — bUnit context held by the fixture, mocked ViewModel, states as `[TestCase]` rows.
