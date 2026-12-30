#!/usr/bin/env bash
set -euo pipefail

solution=Pigeon.Messaging.sln
config=Release
version_args=()
version="${INTERNAL_VERSION:-${PUBLIC_VERSION:-}}"
if [[ -n "$version" ]]; then
  version_args=("-p:Version=$version" "-p:PackageVersion=$version"
    "-p:MinVerVersion=$version" "-p:MinVerVersionOverride=$version" -p:MinVerSkip=true
    -p:ContinuousIntegrationBuild=true)
fi

merge_coverage() (
  set -euo pipefail
  tool_path="$(mktemp -d)"
  trap 'rm -rf "$tool_path"' EXIT
  dotnet tool install dotnet-reportgenerator-globaltool --tool-path "$tool_path" --version 5.5.11
  "$tool_path/reportgenerator" "$@"
)

case "${1:-}" in
  restore)
    dotnet restore "$solution" -p:NuGetAudit=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low \
      -warnaserror:NU1900,NU1901,NU1902,NU1903,NU1904 "${version_args[@]}"
    ;;
  build)
    dotnet build "$solution" --no-restore --configuration "$config" "${version_args[@]}"
    ;;
  analyzers)
    dotnet build "$solution" --no-restore --no-incremental --configuration "$config" \
      -p:RunAnalyzers=true -p:RunAnalyzersDuringBuild=true "${version_args[@]}"
    ;;
  test)
    dotnet test "$solution" --no-build --configuration "$config" --verbosity normal \
      --collect:"XPlat Code Coverage" --results-directory artifacts/coverage/raw "${version_args[@]}"
    merge_coverage \
      "-reports:artifacts/coverage/raw/**/coverage.cobertura.xml" \
      "-targetdir:artifacts/coverage" "-reporttypes:Cobertura" "-verbosity:Warning"
    ;;
  *)
    printf 'Usage: bash eng/verify.sh {restore|build|analyzers|test}\n' >&2
    exit 2
    ;;
esac
