# dotnet environment: everything inside the repository (portable, no absolute paths).
# Used by build_all.sh on Linux/macOS; on Windows use build_windows.ps1 instead.
H2J_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_ROOT="$H2J_ROOT/.dotnet"
export PATH="$H2J_ROOT/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="$H2J_ROOT/.dotnet_home"
export NUGET_PACKAGES="$H2J_ROOT/.nuget/packages"
export DOTNET_GENERATE_ASPNET_PROFILE=0
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
