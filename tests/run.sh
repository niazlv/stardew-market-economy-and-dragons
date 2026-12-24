#!/bin/bash
# Core tests: independent parts run at the same time. Arguments: goods.json with goods from the game, and names of parts.
# Without goods.json a short built-in list is used; without names, all parts run.
base="$PWD"
cd "$(dirname "$0")" && . ../env.sh || exit 1
goods=""
parts=()
for a in "$@"; do
    case "$a" in
        *.json)
            goods="$a"
            if [[ "$a" != /* && -f "$base/$a" ]]; then goods="$base/$a"; fi ;;
        */*|..|.) echo "Unknown part $a"; exit 1 ;;
        *) parts+=("$a") ;;
    esac
done
if [ ${#parts[@]} = 0 ]; then parts=(market trade bots plants diner club saga sagabots family familybots tax taxbots partners partnerbots); fi
"$DOTNET_ROOT/dotnet" build -p:UseSharedCompilation=false -c Release -v q -clp:"ErrorsOnly;NoSummary" -nologo Sim.csproj || exit 1
out="$(mktemp -d)" || exit 1
trap 'rm -rf "$out"' EXIT
pids=()
for part in "${parts[@]}"; do
    nice -n 5 "$DOTNET_ROOT/dotnet" bin/Release/net6.0/Sim.dll "$part" ${goods:+"$goods"} > "$out/$part" 2>&1 &
    pids+=("$!")
done
status=0
for i in "${!parts[@]}"; do
    part="${parts[i]}"
    wait "${pids[i]}" || status=1
    echo "== $part"
    cat "$out/$part"
    grep -q '^PART OK' "$out/$part" || status=1
    grep -q "FAIL\|FAILURES\|Unhandled" "$out/$part" && status=1
done
[ $status = 0 ] && echo "ALL OK" || echo "SOME FAILED"
exit $status
