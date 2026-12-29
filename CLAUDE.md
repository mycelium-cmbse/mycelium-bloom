# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project Overview

Mycelium Bloom is the web client of the Mycelium platform: a Blazor Server application (.NET 10) that connects to a Mycelium Fabric server, lists the projects of the user's organizations and edits SysML v2 models in a workspace (project browser, diagrams, details panel). It consumes the Mycelium SDK (`Mycelium.SDK`, `Mycelium.SDK.REST`) and SysML2.NET, renders BlazorBlueprint components styled by the `Mycelium.Design.Bloom` token package, and follows MVVM with ReactiveUI.

## Build & Test

```bash
dotnet restore Mycelium.Bloom.sln --configfile Nuget.Config
dotnet build Mycelium.Bloom.sln -c Release --no-incremental /p:ContinuousIntegrationBuild=true   # 0 warnings
dotnet test Mycelium.Bloom.sln --filter "FullyQualifiedName~ConnectViewModelTestFixture"
dotnet-coverage collect "dotnet test Mycelium.Bloom.sln --no-build" -f xml -o coverage.xml   # as CI does

# in Mycelium.Bloom/
dotnet msbuild Mycelium.Bloom.csproj -t:VerifyMyceliumStyles      # -t:RegenerateMyceliumStyles after a utility class change
npm ci --ignore-scripts
npm run test:tokens
npm run test:coverage:sonar                                       # JS modules, 80 percent of lines enforced
```

Test framework: **NUnit** with **bUnit** for components and **Moq** for test doubles.

## Mandatory reading

**`DEVELOPMENT_STANDARDS.md`** (repo root, the org-wide document shared with SysML2.NET and Fabric) governs how C# is written. Read it before authoring code in a session where you have not already done so. Parts of this repository predate it; do not copy a neighbouring file instead of reading it.

**`TESTING.md`** (repo root) is the binding specification for every fixture: NUnit, bUnit, ViewModel and JavaScript tests. Read it in full before touching any file under `Mycelium.Bloom.Tests/` or `Mycelium.Bloom/Tests/JavaScript/`.

**Precedence:** `.editorconfig` / analyzer configuration beats prose. This `CLAUDE.md` beats `DEVELOPMENT_STANDARDS.md` where they overlap (see "Project-specific overrides"). `TESTING.md` is authoritative for fixtures.

## Requirements before the Figma

- Behaviour follows the requirements: the SSS, the SRS and `Roles-and-Permissions.md` of the `requirements` repository, then the OMG specifications. Cite the requirement identifier in the issue.
- The Figma governs the look only. It is static and often incomplete: a state, role or default that a requirement defines is built even when it is not drawn; where the two disagree, the requirement wins and the Figma is corrected.
- SysML v2, KerML and Systems Modeling API questions are grounded with the **Hypha** plugin (`hypha:metamodel-lookup`, `hypha:spec-citation`, `hypha:api-lookup`) before relying on memory, as in SysML2.NET.

## Architecture

### Layers

| Folder | Holds | Never holds |
|---|---|---|
| `Components/` (`.razor` + `.razor.cs` + `.razor.css`) | markup, bindings, navigation, focus, JS interop, view-only state (hover, collapsed, the search text and filters of a list, paging) | service calls, business rules, enable rules |
| `ViewModel/` | screen state, `ReactiveCommand`s, `CanX` flags, `IsBusy`, `Errors`, the rows of a list | `NavigationManager`, `IJSRuntime`, display text, search, filter, sort or paging |
| `Core/` | Bloom services behind interfaces, configuration options, the shared `ErrorCodes` | anything a console client of the stack would also need (it goes to the SDK) |
| `Model/` | UI-only presentation types | copies of SDK or SysML2.NET types |
| `Extensions/` | one `<Type>Extensions` class per extended type, C# 14 extension blocks | static `*Helper` or `*Formatter` classes |

### The SDK first

Code that any client of the stack would need (the server session, data access, domain rules, mappings, extension methods on SDK types) is written in `mycelium-sdk`, released as a package and consumed here. Bloom keeps views, ViewModels, navigation and UI state. Before adding a service to `Core/`, ask: *would a console client need it?* Yes means an SDK issue first; unsure means ask the maintainers.

- Logic and views use the **POCO** types (`Mycelium.SDK.POCO`, SysML2.NET POCOs), never the DTO types, which are for transfer.
- Use the SDK enums; do not add a Bloom enum for a UI case.
- A missing SDK property is reported as an SDK issue, never copied into a Bloom type.

### Errors: `ErrorOr`

- Services return `ErrorOr<T>`; an expected refusal is an error, never an exception. Only a misused argument throws.
- `Core/ErrorCodes.cs` (`NotFound`, `Forbidden`, `Conflict`, `Validation`, `Unavailable`) is the only list of codes; no `<Feature>ErrorCodes` class and no code string at a call site. What a screen must tell apart travels in the description and the metadata, read with the `ErrorType`.
- A ViewModel exposes the errors of its last operation as `IReadOnlyList<Error> Errors` (or two lists when the view shows them in two places), replaced at each operation.

### Configuration

A timeout, host, delay, size or secret comes from `IConfiguration`: an options class with `public const string SectionName`, bound and validated with `AddOptions<T>().Bind(...).Validate(...).ValidateOnStart()`, its default in `appsettings.json`, overridden per deployment by an environment variable `Section__Key`. Placeholder switches live in `appsettings.Development.json` only. Secrets come from environment variables only.

## MVVM and ReactiveUI (MANDATORY)

**The ViewModel does the work; the view binds and navigates.** Everything a console application could reuse (state, commands, enable rules, error splitting, navigation targets) is in the ViewModel and tested without bUnit. The component holds only what depends on the browser.

### ViewModels

- Inherit `DisposableViewModel` when the ViewModel owns subscriptions or commands; add each to `this.Disposables` and declare no `Dispose()` of your own. Every `Subscribe` and every `ReactiveCommand` is disposed.
- State is a reactive property: `set => this.RaiseAndSetIfChanged(ref field, value);`, with no extra guard and no extra `RaisePropertyChanged`. Use `ObservableAsPropertyHelper` (`ToProperty`) only for a value derived from another observable; never a private `Subject<T>` to feed it.
- Expose a read-write reactive property, not `SelectX` / `SetX` / `ToggleX` / `ClearX` methods.
- A ViewModel interface declares the ViewModel's contract: its state, commands and `CanX` flags. It does not extend `IReactiveObject`, whose `RaisePropertyChanging` / `RaisePropertyChanged` belong to the implementation. It extends `INotifyPropertyChanged` when a component binds it through the reactive base, and `IDisposable` when its owner disposes it.
- Actions are `ReactiveCommand`s. Loading is `IsBusy`, fed by `Command.IsExecuting`; never a hand-set `IsLoading` pair. Every command subscribes `ThrownExceptions` and leaves a coherent state.
- **An enable rule is a `CanX` property fed by `Command.CanExecute`**, never restated in markup.
- React with `WhenAnyValue(...)`; subscribe directly and call a synchronous method directly (`.Skip(1).Subscribe(_ => this.Errors = [])`), no thread hop for a source that does not exist.
- A list is a DynamicData `SourceList<T>` (or `SourceCache<T, TKey>`) bound to a `ReadOnlyObservableCollection<T>`; the ViewModel exposes the `ISourceList<T>` so another ViewModel can add a created item without a new request.
- A list ViewModel holds the rows, the CRUD commands, `IsBusy` and `Errors` only. **Search, filters, sort and paging belong to the view**; services take no filter or page parameter and return the whole list. No `*State` enum, no display text, no counts, no page size in a ViewModel.
- No `NavigationManager`, `IJSRuntime`, clipboard, toast or focus in a ViewModel. The ViewModel exposes the target (`ServerBasePath`, a route built by a routes helper) or raises an `Interaction`; the component navigates.
- A component that decides (a gate, a guard) has its own ViewModel; it never writes another screen's ViewModel.
- A table row binds a row ViewModel (`<Feature>RowViewModel`) that holds its text and its links, built with one `now` and `CultureInfo.InvariantCulture`; never a transport DTO, `TimeProvider` or `Humanize` in a page.
- A context that every workspace page and the header need (the opened project) is opened once, by the layout, into a scoped ViewModel that the header only reads; a header widget never fetches or navigates for the page.
- `Command.Execute().ToTask()` rethrows the command's exception even when `ThrownExceptions` is subscribed: the ViewModel catches an unexpected failure itself and turns it into `Errors`.
- A return address (start page, sign-in) carries every parameter the page needs to come back, not only an identifier.
- Time comes from an injected `TimeProvider`; one `now` per load.
- Constructors take at most seven parameters; extract a shared component or service before the second copy.

### Lifetimes

- A circuit-wide ViewModel (context, header) is registered **scoped** and injected through `BloomReactiveInjectableComponentBase<TViewModel>`; the layout that feeds it resets its input when it is disposed.
- A ViewModel owned by one component instance (a dialog, a row, a gate) is created by a scoped `Func<TViewModel>` built with `ActivatorUtilities.CreateInstance` and disposed by its owner. Never register a disposable ViewModel as transient.
- No null check of an injected ViewModel.

### Components

- A component's own ViewModel is its `ViewModel` property, typed after the component. A child reports to its parent through an `EventCallback`; siblings share state through a reactive service. Never pass a parent ViewModel as a `[Parameter]`.
- Bind events to a component handler that calls the ViewModel (`OnClick="this.OnConnectClicked"`), not to a ViewModel method.
- No manual `StateHasChanged`: the reactive base class re-renders on property changes.
- An unknown or forbidden page context calls `NavigationManager.NotFound()` during initialisation; an unexpected failure goes to `/Error`.

```csharp
// Bad: the rule lives in the markup and the error split in code-behind
<BbButton Disabled="@(this.ViewModel.IsBusy || string.IsNullOrWhiteSpace(this.ViewModel.ServerAddress))" />

// Good: the ViewModel owns the rule, the view binds
this.Connect = ReactiveCommand.CreateFromTask(this.ConnectAsync, canConnect);
this.Disposables.Add(this.Connect.CanExecute.Subscribe(canExecute => this.CanConnect = canExecute));

<BbButton Disabled="!this.ViewModel.CanConnect" OnClick="this.OnConnectClicked" />
```

## C# first, JavaScript last

- **Write behaviour in C# and Blazor.** JavaScript is used only where the browser leaves no choice (focus, a global key listener, measuring the DOM, a file upload outside the SignalR circuit) or for the framework's own template script.
- JS lives in a collocated `Component.razor.js` module, is called only from that component, and never from a service or a ViewModel.
- A module executes what C# configures: keys, delays and settings are component parameters passed as arguments or `data-*` attributes, never hard-coded.
- Every module has JSDoc on the file and on each function, and its cases in `Mycelium.Bloom/Tests/JavaScript/InteropModules.test.js` (80 percent of lines enforced).
- No TypeScript, no bundler, no new npm runtime dependency.

## Components and styling

- New screens are built from **BlazorBlueprint `Bb*` components** (`BbButton`, `BbInputGroup`, `BbDropdownMenu`, `BbSelect`, `BbDataTable`, `BbPagination`, `BbDialog`, `BbEmpty`, `BbBadge`, `BbAvatar`...). Never write a Bloom copy of a Blueprint component; when Blueprint has nothing for a design element, ask the maintainers before creating a component.
- **Every style value comes from the `Mycelium.Design.Bloom` package** (`var(--token)` with the exact name the package defines). No hex colour, `rgb()`, pixel size, spacing or radius literal, no `!important`, no invented variable. A value with no token is a design gap reported to the design owner; a feature PR never bumps the package.
- The look is brought to the Figma with scoped CSS (`::deep` on a class the view passes to the component, `Class="mb-<view>__<part>"`). Portal overlays take an opt-in global class (`.mb-menu`), never a global `[role=...]` selector.
- The generated Tailwind output `wwwroot/css/app.css` is never hand-edited; regenerate it with `-t:RegenerateMyceliumStyles`.

## Key conventions

- **Paths are ALWAYS repo-relative — NEVER absolute**, in every authored artifact (comments, XML docs, messages, commits, PRs, issues). Forward slashes.
- Every `.cs` file opens with the Starion Apache-2.0 header defined in `.editorconfig` (`file_header_template`).
- Block-scoped namespaces, `using` directives **inside** the namespace, `this.` on instance members, no `_` prefix, no regions (`.github/CONTRIBUTING.md`).
- A namespace used by many files goes once in `Mycelium.Bloom.csproj` (`<Using Include="..." />`) and, for components, in `Components/_Imports.razor`.
- One public type per file, nested types included.
- A call, a signature or a parameter list stays on one line.
- C# 14: the `field` keyword in reactive setters, extension blocks (`extension(IUser user) { ... }`) for extension members.
- Text helpers: **Humanizer** (`Humanize`, `ToQuantity`) before any hand-written formatter.
- Branches: `<issue-number>-feature-<slug>` or `<issue-number>-bug-<slug>`, from `development`. PR title `[Feature] <Title> (#<n>)` or `[Bug] <Title> (#<n>)`; commits one line, `[Add]`, `[Update]`, `[Remove]`, `[Fix]`, `[Test]`. PRs are squash-merged into `development`; `main` is downstream only.
- A third-party file that ships (font, icon, script) gets a `NOTICE` block, an entry in `THIRD_PARTY_LICENSES` and a `SOURCE.md` next to it. Check the licence allows commercial use before adding any package.
- CI: `CodeQuality.yml` (build, tests, JS coverage, SonarCloud), `codeql-analysis.yml`, `nuget-reference-check.yml`, `container-image.yml` (Trivy). A feature PR never changes a workflow or the Sonar setup.
- License: Apache 2.0.

## Branch & PR workflow (MANDATORY)

Direct pushes to `development` or `main` are forbidden. All work lives on a feature branch.

1. The agent **must NOT commit, EVER.** The user reviews `git diff` and commits.
2. The agent **must NOT push, open PRs or merge** unless the user explicitly asks in the conversation.
3. Before a push or a PR, the branch is rebased on the current `origin/development` and the local gate (Build & Test above) is green.
4. At the end of a task, the agent stops with the in-scope files, the test counts and a pre-filled one-line commit message, with no trailer and no "Generated with" footer. Stage by path, never `git add -A` or `.`.
5. Never `--no-verify`, never a force push to `development` or `main`.

Keep PRs small (about 200 to 400 added lines: one page, one dialog, one form or one service) unless the work implements one requirement. A gap noticed on the way becomes an issue, not code in the PR.

## Comments: write as few as possible

Same rule as SysML2.NET. No `//` comment in a body, no `@* *@` in a view, no `/* */` in a stylesheet, in product code, tests and CSS. Rename or extract first; the reason goes in the XML doc, the issue or the PR. XML docs stay required on every production type and member (`DEVELOPMENT_STANDARDS.md` §5.1), one sentence per tag, two at most, no `<inheritdoc />`. A placeholder model or service that a Fabric type will replace carries a `<remarks>` saying so.

## Project-specific overrides of `DEVELOPMENT_STANDARDS.md`

| § | Override | Why |
|---|---|---|
| 1.1 | A reactive property uses the C# 14 `field` keyword in its setter, which is an auto-property with change notification | `RaiseAndSetIfChanged` needs a reference to the storage |
| 1.11 | Nullable reference types are **disabled** (stance 1) | the project file sets `<Nullable>disable</Nullable>` |
| 5.1 | A Razor component documents its class in `.razor.cs`; markup carries no comment | views hold no logic to explain |
| 8.1 | The agent does not push an empty branch after creating it; the user pushes | the user owns every push in this repository |
