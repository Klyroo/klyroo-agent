# Contributing to klyroo-agent

Thanks for helping build Klyroo. This guide takes you from a fresh clone to a merged pull request: what kind of help is most useful, how to get a working build, where the code lives, and what a reviewer looks for. Klyroo is a family of independent repositories, each with its own issues, tests, versions and releases, so a change usually belongs to exactly one of them. This one is **Klyroo.Agent**, the bridge that lets AI agents read and act on Klyroo forms, dashboards and spreadsheet imports.

## Ways to contribute

You do not need to write C# to make a difference here, and none of these needs permission first:

| Contribution | Where to start | Good to know |
| :--- | :--- | :--- |
| Fix a small, well-scoped problem | Issues labelled [good first issue](https://github.com/Klyroo/klyroo-agent/issues?q=is%3Aopen+label%3A%22good+first+issue%22) | Each one names the files involved and how to check the result. Comment on it to say you are taking it. |
| Test the browser runtime | `packages/agent/test/act.test.mjs` | The tests cover `act` and its policies. `registerWebMcp` and the caps of `snapshot` (100 elements) and `query` (50 matches) are documented in [Concepts](docs/concepts.md#the-browser-runtime) but have no test yet. JavaScript only, no dependencies. |
| Improve the docs | `README.md` and `docs/` | Every page of [agent.klyroo.xyz](https://agent.klyroo.xyz/) links to its source with "Edit this page". A clearer sentence, a missing step or a fixed example all count. |
| Add a test of the bridge | `tests/Klyroo.Agent.Tests` and `tests/Klyroo.Agent.AI.Tests` (xUnit v3) | A test that pins down a behavior the docs promise but no test checks is always welcome. The bridge is plain C#, so these tests need no browser. |
| Try it with your own model | [Use the bridge with Microsoft.Extensions.AI](docs/guides.md#use-the-bridge-with-microsoftextensionsai) | A tool description or an error message that a real model misreads is a useful issue: quote the call and what the model did next. |
| Help someone else | [Discord](https://klyroo.xyz/discord/), [Discussions](https://github.com/Klyroo/klyroo-agent/discussions) and open issues | Reproducing a reported bug, or answering a question you know the answer to, saves a maintainer time. |

For anything larger than a bug fix (a new action, a new kind of component, a change to the JSON a tool returns), open an issue or a discussion first so the design is agreed before you write code. That conversation avoids a pull request that cannot be merged as written.

## Your first pull request

1. **Clone the repository next to its siblings.** `Klyroo.Agent` references `klyroo-form`, `klyroo-dashboard` and `klyroo-spreadsheet` by relative path (`../klyroo-form`, ...), and CI checks out every sibling the same way, so the simplest setup is the whole family in one folder:

   ```bash
   mkdir klyroo && cd klyroo
   for r in ui query db table form dashboard display spreadsheet guides agent hotkey stack; do
     git clone https://github.com/klyroo/klyroo-$r.git
   done
   cd klyroo-agent
   ```

   Fork `klyroo-agent` on GitHub first if you do not have write access, and clone your fork in its place. If you only want to build this repository, `klyroo-form`, `klyroo-dashboard` and `klyroo-spreadsheet` are the siblings it references.

2. **Install the .NET 11 SDK.** `global.json` pins 11.0.100 and rolls forward to a newer major. Install it from [dot.net](https://dot.net). Node.js 22 or later is only needed for the browser runtime tests.

3. **Build and run the tests** to confirm your setup before you change anything:

   ```bash
   dotnet build Klyroo.Agent.slnx -c Release
   dotnet test Klyroo.Agent.slnx -c Release --no-build
   ```

4. **Branch, change, test.** Name the branch after the change (`fix/ambiguous-label-message`, `docs/dashboard-filter-example`), make the change with a test, and run the tests again.

5. **Format and open the pull request.** Run `dotnet format Klyroo.Agent.slnx --include src/ tests/` on the files you touched, push, and open a pull request against `main`. The template lists what the reviewer will check.

## How the code is organised

```mermaid
flowchart LR
    AC["Klyroo.Agent.Core<br/>models, values, UndoStack"] --> A["Klyroo.Agent<br/>AgentBridgeService, browser runtime"]
    FC["Klyroo.Form.Core<br/>(klyroo-form)"] --> A
    DC["Klyroo.Dashboard.Core<br/>(klyroo-dashboard)"] --> A
    SC["Klyroo.Spreadsheet.Core<br/>(klyroo-spreadsheet)"] --> A
    A --> AI["Klyroo.Agent.AI<br/>AIFunction wrappers"]
    MEAI["Microsoft.Extensions.AI.Abstractions<br/>(NuGet)"] --> AI
    ACW["Microsoft.AspNetCore.Components.Web<br/>(NuGet)"] --> A
    JS["packages/agent/index.js<br/>browser runtime source"] -. "same file" .-> A
```

`Klyroo.Agent.Core` has no dependencies and is checked by the NativeAOT and trimming analyzers in CI, so code there must not use reflection that the trimmer cannot see. `Klyroo.Agent` holds the behavior and needs the Core packages of the three libraries whose controllers it registers. `Klyroo.Agent.AI` adds nothing to the bridge itself: it wraps the three tools as `AIFunction` instances and adds the approval step.

| Path | What lives there |
| :--- | :--- |
| `src/Klyroo.Agent.Core/AgentBridgeModels.cs` | The records of a snapshot, a query, a step, a result and an observed change, the tool definition, and `UndoStack<T>`. |
| `src/Klyroo.Agent.Core/AgentValue.cs`, `AgentArgument.cs`, `AgentRecords.cs`, `AgentToolResult.cs` | The typed values the bridge reports, the arguments an agent sends, the query records and the tool results (closed hierarchies, no `object`). |
| `src/Klyroo.Agent/AgentBridgeService.cs` | The service: `RegisterDashboard`, `Snapshot`, `Query`, `ActAsync`, `Observe`, `AllowPolicy` and the step resolution described in [Concepts](docs/concepts.md#how-a-step-is-resolved). |
| `src/Klyroo.Agent/AgentBridgeService.Form.cs` | `RegisterForm`: which component kind and actions each form field gets, off-page fields and sensitive fields. |
| `src/Klyroo.Agent/AgentBridgeService.Spreadsheet.cs` | `RegisterSpreadsheet`: the summary value, the `rows`, `issues`, `columns`, `headers` and `questions` collections, and the import actions. |
| `src/Klyroo.Agent/AgentBridgeService.Tools.cs` | `GetToolDefinitions` and `InvokeToolAsync`: the JSON schemas of the tools and the parsing of raw tool calls. |
| `src/Klyroo.Agent/AgentArgs.cs`, `AgentLog.cs` | Reading step arguments from JSON, and the log messages written to `AgentBridgeService.Logger`. |
| `src/Klyroo.Agent/KlyrooAgentServiceCollectionExtensions.cs` | `AddKlyrooAgent()`. |
| `src/Klyroo.Agent/wwwroot/klyroo-agent.js` | The browser runtime as served from `_content/Klyroo.Agent/`. It must stay identical to `packages/agent/index.js` (see below). |
| `src/Klyroo.Agent.AI` | `AsAIFunctions()` and `AgentAIFunctionOptions`: the bridge as `Microsoft.Extensions.AI` functions, with `act_with_approval`. |
| `packages/agent` | `@klyroo/agent`: the source of the browser runtime, its npm manifest (not published) and its `node --test` tests. |
| `tests/Klyroo.Agent.Tests` | xUnit v3 tests of the bridge: policies, form value coercion, visibility, spreadsheet adapter, tool definitions. |
| `tests/Klyroo.Agent.AI.Tests` | Tests of the AI functions and of a chat loop, and `Golden/`, the JSON each tool must return byte for byte. |
| `examples/HeadlessAgentExample` | A console app that registers a form and runs steps against it. |
| `skills/klyroo-agent/SKILL.md` | A short description of the library for coding assistants. Keep it in step with the public API. |
| `docs/` | The pages of [agent.klyroo.xyz](https://agent.klyroo.xyz/). `docs/api-reference.md` is generated: do not edit it by hand. |

[Concepts](docs/concepts.md) explains how a step is found, checked, approved and run, and is the best page to read before a change to `ActAsync` or to a register method.

## Build, test, format

```bash
dotnet build Klyroo.Agent.slnx -c Release
dotnet test Klyroo.Agent.slnx -c Release --no-build
dotnet format Klyroo.Agent.slnx --include src/ tests/   # fix formatting of the files you touched
node --test packages/agent/test/act.test.mjs           # only after a change to the browser runtime
```

`src/Klyroo.Agent.Chat/wwwroot/klyroo-agent-chat.css` is generated: after adding or removing a Tailwind class in `src/Klyroo.Agent.Chat`, run `build/build-css.sh` and commit the result with the change.

The build treats warnings as errors and nullable reference types are enabled everywhere: fix a warning instead of suppressing it, and justify any `#pragma` or `[SuppressMessage]` in the code. CI reports formatting without failing the build yet, so format the files you touch.

## The browser runtime

The browser runtime is a plain ES module with no imports, edited by hand: there is no build step. It exists twice, as `packages/agent/index.js` and as `src/Klyroo.Agent/wwwroot/klyroo-agent.js`, and the two files must stay identical. Edit `packages/agent/index.js`, copy it over the `wwwroot` file, and check both before you commit:

```bash
cp packages/agent/index.js src/Klyroo.Agent/wwwroot/klyroo-agent.js
cmp packages/agent/index.js src/Klyroo.Agent/wwwroot/klyroo-agent.js
node --test packages/agent/test/act.test.mjs   # or npm test in packages/agent (Node 22 or later, no dependencies)
```

`tests/Klyroo.Agent.Tests/ToolDefinitionTests.cs` reads the `wwwroot` copy to check that every argument of the module's `query` tool also exists in the `query` schema of `GetToolDefinitions`, so a new argument on the JavaScript side needs its .NET counterpart.

## The JSON a model reads

What the tools return is a contract with the models and prompts that already use them. `JsonCompatibilityTests` in `tests/Klyroo.Agent.AI.Tests` runs a fixed scenario and compares every result with a file in `Golden/`, byte for byte. When a change to that JSON is intended, edit the golden file by hand, and say in the pull request what changed and why, as the comment at the top of the test does for the two values that already differ on purpose.

## Documentation site

`README.md` and the pages of `docs/` are published as a site at https://agent.klyroo.xyz/ by `.github/workflows/docs.yml`, on every push to `main` that touches them. The site reads the files as they are (the title of a page is its first heading), so edit the Markdown. What the Markdown cannot say is in `docs/site.yml`: the title and tagline of the home page, the install command, the NuGet packages linked from the header, the order and grouping of the pages and the accent color. The site itself is built from the klyroo-stack repository (`docs-site/`, whose README lists every setting).

A few rules keep the README and the site in agreement:

- The site does not render raw HTML, so write plain Markdown.
- The home page reads the `Features` list, the `Packages` table and the `Klyroo ecosystem` table of the README: keep their headings and their shape.
- A line made only of linked images (the badges, the screenshot, the contributors) is shown on GitHub and left out of the site, which has its own header and demonstration.
- Images use absolute `https://` addresses, and an image stored in the repository is linked through `https://raw.githubusercontent.com/...`: the site does not serve files from the repository.

Preview it from the folder that holds this repository, `klyroo-stack` and `klyroo-ui`:

```bash
dotnet run -c Release --project klyroo-stack/docs-site/Klyroo.Docs.Site -- --repo klyroo-agent   # http://localhost:5000/
```

The build of the site stops on a link, an anchor or a file that leads nowhere, so a link to another page of `docs/` or to a file of the repository has to be right.

## Workflow

1. **Discuss first** for anything larger than a bug fix: open an issue (or comment on an existing one) so the design is agreed before you write code.
2. **Fork and branch** from `main`. Name the branch after the change: `feat/<short-topic>`, `fix/<short-topic>`, `docs/<short-topic>`, `refactor/...`, `test/...`, `ci/...` or `chore/...`.
3. **Commit** with [Conventional Commits](https://www.conventionalcommits.org/):

   ```text
   <type>(<optional scope>): <summary in the imperative, lower case, no period>

   <body: what and why, wrapped at 100 columns>

   BREAKING CHANGE: <what breaks and how to migrate>   # only when it applies
   ```

   Types: `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`. A `!` after the type (`feat!:`) or a `BREAKING CHANGE:` footer marks a breaking change.
4. **Open a pull request** against `main` and fill in the template. A draft pull request is a good way to ask for early feedback on a direction.

## What a pull request needs

- **One concern per pull request.** Unrelated refactors or reformatting go in their own pull request.
- **Tests.** A bug fix comes with a test that fails without it; a feature comes with tests of its public behavior. Never delete or disable a test to make a build pass: fix the cause, or explain in the pull request why the test was wrong.
- **Public API.** Every public type and member has XML documentation. A change to a public API is called out in the pull request; a breaking one needs a `BREAKING CHANGE:` footer and an entry in `CHANGELOG.md`.
- **Documentation.** Update `README.md` and `docs/` when behavior or usage changes. Examples must compile against the real API: never document an API that does not exist.
- **Changelog.** Add a line under `## [Unreleased]` in `CHANGELOG.md` for any user-visible change.
- **CI is green**: restore, build, tests, browser runtime tests, NativeAOT/trimming analyzers where they apply, and packaging.

## Review

A maintainer reviews every pull request. Expect questions about the public API, render modes (Static SSR, Interactive Server, WebAssembly, MAUI Blazor Hybrid), accessibility and NativeAOT compatibility, and for this library about what a model can read or change: a new action or a new value in a result is something a model will rely on. At least one maintainer approval and a green CI are required; the pull request is squash-merged, so its title must be a valid Conventional Commit. If a review asks for changes, push new commits to the same branch rather than force-pushing, so the reviewer can see what changed since their last pass.

## Versioning and releases

Klyroo.Agent follows [Semantic Versioning](https://semver.org/). While the version is `0.x`, minor versions may contain breaking changes, always listed in the changelog. [Versioning and migration](https://github.com/Klyroo/klyroo-stack/blob/main/docs/versioning.md) has the full policy: what the promise covers and how an API is removed. The version lives in `build/Version.props` (`VersionPrefix` / `VersionSuffix`) and is the same in the twelve Klyroo repositories, which release together. Maintainers release by bumping it in each of them, moving the `Unreleased` changelog entries under the new version, and running `build/tag-release.sh` from klyroo-stack: it checks that every repository is clean, on an up-to-date `main`, at that version and with a changelog section for it, then `--tag` creates the `v<version>` tags without pushing them. Pushing the tags starts the release workflows. Each one waits for the same tag in the sibling repositories and builds them at that tag, checks that the tag matches the version, builds, tests, packs, and waits for approval before publishing to NuGet and creating the GitHub Release. `@klyroo/agent` is not published to npm.

## Issues

- **Bug**: use the bug template, with the package version, the render mode or platform, and a minimal reproduction.
- **Feature**: use the feature template and describe the problem before the solution.
- **Documentation**: use the documentation template, with the page and what is wrong or missing.
- **Security**: never in a public issue; follow [SECURITY.md](./SECURITY.md).
- **Question**: ask on [Discord](https://klyroo.xyz/discord/) for a quick answer, or in [GitHub Discussions](https://github.com/Klyroo/klyroo-agent/discussions) when the answer should stay findable.

## Recognition

Once your first pull request is merged, your name appears in the [contributor graph](https://github.com/Klyroo/klyroo-agent/graphs/contributors) of the repository, and in the contributors image of the README the next time contrib.rocks refreshes it.

By contributing you agree that your contribution is licensed under the [MIT License](./LICENSE) and that you follow the [Code of Conduct](./CODE_OF_CONDUCT.md).
