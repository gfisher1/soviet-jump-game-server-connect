#!/usr/bin/env bash
# Builds SjgServerConnect.dll with Mono's C# compiler (mcs).
# Usage: ./build.sh [/path/to/game] [output-dir]
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$here"
game_dir="${1:-${SJG_GAME_DIR:-/project/Soviet Jump Game}}"
out_dir="${2:-$repo/dist}"
api_dll="${SJG_API_DLL:-$repo/../soviet-jump-game-api/dist/SjgApi.dll}"
auth_dll="${SJG_AUTH_DLL:-$repo/../soviet-jump-game-auth/dist/SjgAuth.dll}"

managed="$game_dir/SovietJumpGame_Data/Managed"
bepinex="$game_dir/BepInEx/core"

[[ -d "$managed" ]] || { echo "error: no '$managed' (pass the game dir)" >&2; exit 1; }
[[ -f "$bepinex/BepInEx.dll" ]] || { echo "error: BepInEx not installed in '$game_dir'" >&2; exit 1; }
[[ -f "$api_dll" ]] || { echo "error: build SjgApi first, or set SJG_API_DLL" >&2; exit 1; }
[[ -f "$auth_dll" ]] || { echo "error: build SjgAuth first, or set SJG_AUTH_DLL" >&2; exit 1; }

mkdir -p "$out_dir"
refs=(
  "$bepinex/BepInEx.dll" "$bepinex/0Harmony.dll" "$api_dll" "$auth_dll"
  "$managed/UnityEngine.dll" "$managed/UnityEngine.CoreModule.dll"
  "$managed/UnityEngine.UnityWebRequestModule.dll"
  "$managed/Scripts.dll" "$managed/bolt.dll" "$managed/bolt.user.dll"
  "$managed/udpkit.common.dll" "$managed/PlayFab.dll" "$managed/netstandard.dll"
  "$managed/Facepunch.Steamworks.Win64.dll" "$managed/Newtonsoft.Json.dll"
  "$managed/UnityEngine.InputLegacyModule.dll" "$managed/UniRx.Async.dll"
  "$managed/Sirenix.Serialization.dll" "$managed/Sirenix.Utilities.dll"
  "$managed/Sirenix.OdinInspector.Attributes.dll"
)
ref_args=(); for r in "${refs[@]}"; do ref_args+=("-r:$r"); done

echo "Compiling SjgServerConnect -> $out_dir/SjgServerConnect.dll"
mcs -target:library -optimize+ -out:"$out_dir/SjgServerConnect.dll" "${ref_args[@]}" "$here/src/"*.cs
echo "Done."
