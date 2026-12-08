#!/usr/bin/env bash
set -euo pipefail

buildExitCode=0
message=""

cd "$(dirname "$0")"
cd ../DatabaseLibraryNet

error()
{
	echo "$message"
	exit "$buildExitCode"
}

publish()
{
	# Capture exit codes explicitly so set -e reports the message first.
	buildExitCode=0
	command -v gh >/dev/null 2>&1 || buildExitCode=$?
	if [ "$buildExitCode" -ne 0 ]; then
		message="GitHub CLI is required. Install gh and run gh auth login."
		error
	fi

	# Get Project Version
	projectVersion=$(dotnet msbuild -nologo -getProperty:Version) || true

	if [ -z "$projectVersion" ]; then
		buildExitCode=1
		message="Unable to read the project version."
		error
	fi

	echo "Requesting publication of version $projectVersion from main."
	gh workflow run dotnet.yml --ref main -F publish=true \
		-f version="$projectVersion" \
		--repo jamesjohnmcguire/DigitalZenWorks.Database.ToolKit \
		|| buildExitCode=$?

	if [ "$buildExitCode" -ne 0 ]; then
		message="Problem Running: gh workflow run dotnet.yml"
		error
	fi

	echo "Workflow requested. GitHub will build, test, and publish the package."
	echo "Use gh run watch from the Database.ToolKit repository to follow its progress."
}

action="${1:-}"

if [ "${action,,}" = "publish" ]; then
	publish
	exit 0
fi

# default
dotnet build --configuration Release -p:PlatformTarget=AnyCPU \
	-p:Prefer32Bit=false
