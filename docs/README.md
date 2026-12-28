# Klyroo.Agent documentation

The documentation follows the [Diátaxis](https://diataxis.fr/) structure: a tutorial to wire your first agent-operated form, how-to guides for approval policies and LLM tools, reference pages for APIs and platforms, and an explanation of the bridge model.

## Tutorial

- [Getting started](getting-started.md): install the packages, register the bridge and let an agent edit a form, first from a console app and then from a Blazor component.

## How-to guides

- [Guides](guides.md): require approval for consequential actions, drive wizards, dashboards and spreadsheet imports, expose the tools to an LLM, audit changes, use the browser runtime, and test it all.
- [Add a streaming chat with KlyAgentChat](chat.md): a ready-made chat for any `IChatClient`, with streaming, Stop, safe Markdown, tool calls, inline approvals for the bridge, Retry, Regenerate, Edit and twelve locales.

## Reference

- [API reference](api-reference.md): every public type and member, generated from the XML documentation.
- [Platforms](platforms.md): render modes, .NET MAUI Blazor Hybrid, NativeAOT and trimming.
- [FAQ](faq.md): troubleshooting, known limitations and frequent questions.
- [Changelog](../CHANGELOG.md): what each release contains.

## Explanation

- [Concepts](concepts.md): the bridge model, how a step is resolved and checked, the split between the two packages, and the browser runtime.
