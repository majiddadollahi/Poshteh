#!/usr/bin/env bash
# Generates, builds, tests and runs the four template variants (default / --ModularMonolith, each with and
# without --with-identities) against a LOCAL package feed, and checks what each variant must and must not contain.
#
# Usage: tools/Test-TemplateMatrix.sh <feed-dir> <work-dir>
#   <feed-dir>  folder with the freshly packed Poshteh.*.nupkg (including Poshteh.Templates)
#   <work-dir>  empty scratch folder (template hive, package cache and generated apps go here)
# Optional:   POSHTEH_TEMPLATE_SQL (or POSHTEH_IDENTITIES_SQL / POSHTEH_SQL)  SQL Server connection string WITHOUT a
#             database; when set, every variant is also started in Development against a throw-away database
#             (the generated apps use SQL Server for their own data and for Identities).
#
# Isolation: templates are installed into a custom hive and packages restored into <work-dir>/packages, so neither
# the user's template list nor the global NuGet cache is touched.
set -uo pipefail

FEED="$(cd "$1" && pwd)"
WORK="$(mkdir -p "$2" && cd "$2" && pwd)"
HIVE="$WORK/hive"
export NUGET_PACKAGES="$WORK/packages"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
FAILURES=0
PORT=5190
VERSION="${POSHTEH_VERSION:-10.1.0}"

pass() { echo "  PASS  $*"; }
fail() { echo "  FAIL  $*"; FAILURES=$((FAILURES + 1)); }
check() { if eval "$2"; then pass "$1"; else fail "$1"; fi; }

dotnet new install "$FEED/Poshteh.Templates.$VERSION.nupkg" --debug:custom-hive "$HIVE" > /dev/null || { echo "template install failed"; exit 1; }

run_case() {
  local name="$1" modular="$2" identities="$3"
  local dir="$WORK/apps/$name" args=()
  [ "$modular" = true ] && args+=(--ModularMonolith)
  [ "$identities" = true ] && args+=(--with-identities)
  echo "== $name (modular=$modular, identities=$identities)"

  dotnet new poshteh -n "$name" -o "$dir" --PoshtehFeed "$FEED" "${args[@]}" --debug:custom-hive "$HIVE" > "$WORK/$name.new.log" 2>&1 \
    || { fail "dotnet new"; return; }

  local safe="${name//-/_}"
  local root="$dir/src/03.Endpoints/$safe.Endpoint.Api" project="$safe.Endpoint.Api"
  if [ "$modular" = true ]; then root="$dir/src/04.Host/$safe.Host.Web"; project="$safe.Host.Web"; fi

  if dotnet build "$dir" -nologo -v q > "$WORK/$name.build.log" 2>&1; then pass "build"; else fail "build (see $WORK/$name.build.log)"; return; fi
  if dotnet test "$dir" --no-build -nologo -v q > "$WORK/$name.test.log" 2>&1; then pass "test"; else fail "test (see $WORK/$name.test.log)"; fi

  local files; files="$(grep -rl "Identities" "$dir" --include=*.cs --include=*.csproj --include=*.props --include=*.json 2>/dev/null | grep -vE '/(bin|obj)/' || true)"
  if [ "$identities" = true ]; then
    check "Poshteh.Identities version in Directory.Packages.props" "grep -q 'Include=\"Poshteh.Identities\" Version=\"\$(PoshtehFrameworkVersion)\"' '$dir/Directory.Packages.props'"
    check "Poshteh.Identities referenced only by the composition root" "[ \"\$(grep -rl 'Include=\"Poshteh.Identities\"' '$dir/src' --include=*.csproj | wc -l)\" = 1 ] && grep -q 'Poshteh.Identities' '$root/$project.csproj'"
    check "Contracts not referenced" "! grep -rq 'Poshteh.Identities.Contracts' '$dir/src' --include=*.csproj"
    check "exactly one AddPoshtehIdentities line" "[ \"\$(grep -c 'AddPoshtehIdentities' '$root/Program.cs')\" = 1 ]"
    check "UseAuthentication/UseAuthorization before MapControllers" "awk '/UseAuthorization/{a=NR} /MapControllers/{m=NR} END{exit !(a && a < m)}' '$root/Program.cs'"
    check "Identities:RoutePrefix in appsettings.json" "grep -q '\"RoutePrefix\": \"identity\"' '$root/appsettings.json'"
    check "random Identities:SetupKey in appsettings.Development.json only" "grep -Eq '\"SetupKey\": \"[0-9A-Fa-f]{32}\"' '$root/appsettings.Development.json' && ! grep -q 'SetupKey' '$root/appsettings.json'"
    check "no Identities source copied into the app" "! grep -rq 'IdentitiesDbContext' '$dir/src' --include=*.cs"
  else
    check "no Identities package, setting, service or file" "[ -z \"$files\" ] && [ ! -e '$root/appsettings.Development.json' ] && [ ! -d '$root/Authentication' ]"
  fi

  check "SQL Server by default: ${safe}DB, Windows authentication, no SQLite" "grep -q 'Database=${safe}DB;Trusted_Connection=True' '$root/appsettings.json' && ! grep -qi 'Password=' '$root/appsettings.json' && ! grep -rqi 'Sqlite' '$dir/src' --include=*.csproj --include=*.json"

  # Run the app and probe it.
  local server="${POSHTEH_TEMPLATE_SQL:-${POSHTEH_IDENTITIES_SQL:-${POSHTEH_SQL:-}}}"
  if [ -z "$server" ]; then echo "  SKIP  run (POSHTEH_TEMPLATE_SQL not set)"; return; fi
  local db="PoshtehTemplate_${safe}_$RANDOM"
  local conn="${server%;};Database=$db"

  PORT=$((PORT + 1))
  local url="http://127.0.0.1:$PORT"
  # exec: the background PID is the app itself, so kill stops it (not just a subshell).
  (cd "$root" && ASPNETCORE_ENVIRONMENT=Development ConnectionStrings__Default="$conn" ConnectionStrings__Identities="$conn" \
     exec dotnet "bin/Debug/net10.0/$project.dll" --urls "$url" > "$WORK/$name.run.log" 2>&1) &
  local pid=$!
  local up=false
  for _ in $(seq 1 60); do
    if curl -s -o /dev/null "$url/swagger/v1/swagger.json"; then up=true; break; fi
    sleep 1
  done

  if [ "$up" = true ]; then
    pass "app started"
    check "sample API still works (GET /api/orders = 200)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' '$url/api/orders')\" = 200 ]"
    local swagger="$WORK/$name.swagger.json"
    curl -s "$url/swagger/v1/swagger.json" > "$swagger"
    if [ "$identities" = true ]; then
      check "identity endpoints closed until host auth is wired (GET /identity/users = 401)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' '$url/identity/users')\" = 401 ]"
      check "Swagger shows /identity/users with the ApiResponse schema" "grep -q '\"/identity/users\"' '$swagger' && grep -q 'ApiResponse' '$swagger'"
      check "migrations applied at startup (Development)" "grep -qi 'applying database migrations at startup' '$WORK/$name.run.log'"
      local key; key="$(grep -Eo '[0-9A-Fa-f]{32}' "$root/appsettings.Development.json")"
      local setup="{\"setupKey\":\"$key\",\"userName\":\"admin\",\"password\":\"Template-Pass-2026\",\"firstName\":\"System\",\"lastName\":\"Admin\"}"
      check "initial setup seeds the empty database (POST /identity/initial = 200)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -d '$setup' '$url/identity/initial')\" = 200 ]"
      check "initial setup runs only once (second POST /identity/initial = 409)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' -H 'Content-Type: application/json' -d '$setup' '$url/identity/initial')\" = 409 ]"
    else
      check "no identity endpoint (GET /identity/users = 404)" "[ \"\$(curl -s -o /dev/null -w '%{http_code}' '$url/identity/users')\" = 404 ]"
      check "Swagger has no /identity path" "! grep -q '/identity/' '$swagger'"
    fi
  else
    fail "app did not start (see $WORK/$name.run.log)"
  fi

  # On Git Bash (Windows) kill only stops the MSYS wrapper; stop the native process by its Windows PID too.
  local winpid; winpid="$(cat "/proc/$pid/winpid" 2> /dev/null || true)"
  kill "$pid" 2> /dev/null
  if [ -n "$winpid" ] && command -v taskkill > /dev/null; then taskkill //F //PID "$winpid" > /dev/null 2>&1; fi
  wait "$pid" 2> /dev/null
  if [ -n "$db" ]; then
    printf '%s\n' "$db" >> "$WORK/databases-to-drop.txt"
  fi
}

run_case "my-app" false false
run_case "shop-id" false true
run_case "ModMono" true false
run_case "mod-id" true true

dotnet new uninstall Poshteh.Templates --debug:custom-hive "$HIVE" > /dev/null 2>&1
echo
if [ "$FAILURES" -eq 0 ]; then echo "ALL CHECKS PASSED"; else echo "$FAILURES CHECK(S) FAILED"; fi
exit "$FAILURES"
