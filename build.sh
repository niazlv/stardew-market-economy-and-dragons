#!/bin/bash
# Builds the mod. With --install it also goes into the game's Mods folder.
cd "$(dirname "$0")" && . ./env.sh || exit 1
[ "$1" = "--install" ] && set -- -p:EnableModDeploy=true
exec "$DOTNET_ROOT/dotnet" build -c Release -v q -clp:NoSummary ValleyExchange.csproj "$@"
