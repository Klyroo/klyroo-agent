#!/usr/bin/env bash
# Rebuilds src/Klyroo.Agent.Chat/wwwroot/klyroo-agent-chat.css: the Tailwind theme variables and the utility classes that the Razor
# and C# sources of src/Klyroo.Agent.Chat use, without the preflight (klyroo.css of Klyroo.UI carries it). Run it when a change adds
# or removes a utility class, and commit the result with the change. Only .razor and .cs files are scanned.
# The rules klyroo.css already holds are left out: a second copy of .flex, loaded later, would win over its .lg:hidden. klyroo-ui and
# klyroo-stack (for the script) have to be next to this repository.
#
#   build/build-css.sh [path-to-tailwindcss-binary]
#
# The binary defaults to the one the Klyroo.UI build downloads (~/.klyroo/tailwind/4.3.5/), the version every Klyroo stylesheet is
# compiled with: building the documentation site or the playground of klyroo-stack fetches it. On another platform, pass the path
# of the tailwindcss v4.3.5 binary for it.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
tw="${1:-$HOME/.klyroo/tailwind/4.3.5/tailwindcss-linux-x64}"
[[ -x "$tw" ]] || { echo "Tailwind binary not found: $tw" >&2; exit 1; }
input="$(mktemp --suffix=.css)"
trap 'rm -f "$input"' EXIT
cat > "$input" <<CSS
@layer theme, base, components, utilities;
@import 'tailwindcss/theme.css' layer(theme);
@import 'tailwindcss/utilities.css' layer(utilities) source(none);
@source '$here/src/Klyroo.Agent.Chat/**/*.{razor,cs}';
CSS
(cd "$here" && "$tw" -i "$input" -o src/Klyroo.Agent.Chat/wwwroot/klyroo-agent-chat.css --minify)
node "$here/../klyroo-stack/build/dedupe-stack-css.mjs" "$here/src/Klyroo.Agent.Chat/wwwroot/klyroo-agent-chat.css"
