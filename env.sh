# Shared build environment: the .NET 6 SDK and caches kept outside the project.
# Your game folder goes into local.env next to this file (git ignores it): export STARDEW_PATH="…/Stardew Valley/Contents/MacOS"
here="$(cd "$(dirname "${BASH_SOURCE[0]:-$0}")" && pwd)"; [ -f "$here/local.env" ] && . "$here/local.env"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.local/share/dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="$HOME/Library/Caches/dotnet-cli" NUGET_PACKAGES="$HOME/Library/Caches/nuget-packages"
mkdir -p "$DOTNET_CLI_HOME"
# No compiler server is left behind: several builds at once would pile up dozens of them, half a gigabyte each.
export UseSharedCompilation=false MSBUILDDISABLENODEREUSE=1
