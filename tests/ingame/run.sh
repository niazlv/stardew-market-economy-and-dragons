#!/bin/bash
# Tests in the live game: independent parts run at the same time. Saves and settings live in a folder of their own, sound is off.
# PARTS="economy ui HostTrade+GuestTrade": a plus joins games of one network, they start together; each pair has its own port.
# Each run writes logs and screenshots to a new folder: <first argument or ~/temp/stardew-market>/<date-time>-ingame
# The games run in the background: no window, no Dock icon, no stolen focus. WATCH=1 shows the windows.
# FAST=1: do not rebuild. LIMIT: how many seconds one game may take.
# Everything is in a function: otherwise editing this file during a run would break that run.
main() {
cd "$(dirname "$0")" && . ../../env.sh || exit 1
out="${1:-$HOME/temp/stardew-market}/$(date +%F-%H%M%S)-$$-ingame"; game="${STARDEW_PATH:?put your game folder into local.env, see env.sh}"; games="${GAMES:-5}"
# No game without a fresh build: it would hang on the title screen.
if [ -z "$FAST" ]; then
../../build.sh || { echo "the mod did not build"; exit 1; }
"$DOTNET_ROOT/dotnet" build -c Release -v q -clp:NoSummary Harness.csproj && "$DOTNET_ROOT/dotnet" build -c Release -v q -clp:NoSummary quiet/Quiet.csproj || { echo "the test mod did not build"; exit 1; }
fi
mkdir -p "$out/mods/ValleyExchange" "$out/mods/Harness" || exit 1
cp -R ../../bin/Release/net6.0/ValleyExchange.dll ../../manifest.json ../../i18n ../../assets "$out/mods/ValleyExchange/"; # EXTRA="path path": other mods, for compatibility checks.
for extra in $EXTRA; do cp -R "$extra" "$out/mods/"; done
cp bin/Release/net6.0/ExchangeHarness.dll manifest.json "$out/mods/Harness/" && cp quiet/bin/Release/net6.0/Quiet.dll "$out/" || exit 1
# Parts named Bare… play without our mod: the library sits next to the test mod only for its references, SMAPI does not see it as a mod.
mkdir -p "$out/bare/Harness"; cp bin/Release/net6.0/ExchangeHarness.dll ../../bin/Release/net6.0/ValleyExchange.dll "$out/bare/Harness/"; sed 's/, "Dependencies": .*/ }/' manifest.json > "$out/bare/Harness/manifest.json"
# Steam achievements must stay untouched: compare the stats file before and after.
stats() { cat "$HOME/Library/Application Support/Steam/appcache/stats/UserGameStats_"*"_413150.bin" 2>/dev/null | shasum; }; before="$(stats)"
# A lock is a folder with its owner's process number inside; once the owner is dead, the lock is free.
take() { for n in $(seq 1 "$games"); do lock="/tmp/valley-game-$n"; if [ -d "$lock" ]; then owner="$(cat "$lock/pid" 2>/dev/null)"; if [ -n "$owner" ] && ! kill -0 "$owner" 2>/dev/null; then rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null; fi; fi; mkdir "$lock" 2>/dev/null && { echo $$ > "$lock/pid"; slot="$lock"; return 0; }; done; return 1; }
drop() { rm -f "$1/pid"; rmdir "$1" 2>/dev/null; }
port=$((25000 + $$ % 20000)); held=(); trap 'for s in "${held[@]}"; do [ "$(cat "$s/pid" 2>/dev/null)" = $$ ] && drop "$s"; done' EXIT; trap 'kill $(jobs -p) 2>/dev/null; exit 1' INT TERM
for group in ${PARTS:-economy ui}; do
  team=(${group//+/ }); port=$((port + 1)); slots=()
  # A group needs all its slots at once: if some are missing, give them back and wait, so that two pairs never block each other.
  while :; do slots=(); for part in "${team[@]}"; do take && slots+=("$slot") || break; done; [ ${#slots[@]} -eq ${#team[@]} ] && break; for s in "${slots[@]}"; do drop "$s"; done; sleep $((2 + RANDOM % 3)); done
  held+=("${slots[@]}"); i=0
  for part in "${team[@]}"; do
    slot="${slots[$i]}"; i=$((i + 1)); mkdir -p "$out/home-$part/StardewValley"
    # A plain window instead of full screen, so that a test never takes over the display.
    echo '<?xml version="1.0" encoding="utf-8"?><StartupPreferences><startMuted>true</startMuted><windowMode>1</windowMode><languageCode>ru</languageCode></StartupPreferences>' > "$out/home-$part/StardewValley/startup_preferences"
    (cd "$game" && PART=$part GROUP="${team[0]}" PORT=$port OUT="$out" XDG_CONFIG_HOME="$out/home-$part" ALSOFT_DRIVERS=null SDL_MAC_BACKGROUND_APP="$([ "$WATCH" = 1 ] && echo 0 || echo 1)" DOTNET_STARTUP_HOOKS="$([ "$WATCH" = 1 ] || echo "$out/Quiet.dll")" timeout -k 5 "${LIMIT:-175}" ./StardewModdingAPI --mods-path "$out/$([[ $part == Bare* ]] && echo bare || echo mods)" --no-terminal > "$out/game-$part.log" 2>&1; drop "$slot") 2>/dev/null &
  done
done
wait; status=0; [ "$before" = "$(stats)" ] && echo "ok   Steam stats untouched" || { echo "FAIL Steam stats changed"; status=1; }; echo "folder: $out"
for part in $(echo ${PARTS:-economy ui} | tr '+' ' '); do echo "== $part"; cat "$out/$part.log" 2>/dev/null || tail -20 "$out/game-$part.log"; grep -h "ERROR" "$out/home-$part/StardewValley/ErrorLogs/"*.txt | sort -k3 | uniq -c -f3 | head -6; grep -hq "ERROR .*This mod failed" "$out/home-$part/StardewValley/ErrorLogs/"*.txt && { echo "FAIL mod errors in the SMAPI log: $part"; status=1; }; grep -q "ALL OK" "$out/$part.log" 2>/dev/null || status=1; done; exit $status
}
main "$@"
