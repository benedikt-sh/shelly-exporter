#!/usr/bin/env bash
# Sets the version in the csproj, commits it and creates the annotated tag that triggers the release workflow.
# Nothing is pushed, the push command is printed at the end.

set -euo pipefail

readonly release_branch="main"
readonly project_file="ShellyExporter.Cli/ShellyExporter.Cli.csproj"
readonly version_pattern='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

read_project_version()
{
	sed \
		--quiet \
		--expression 's|.*<Version>\(.*\)</Version>.*|\1|p' \
		"${project_file}"
}

write_project_version()
{
	local version="$1"

	sed \
		--in-place \
		--expression "s|<Version>.*</Version>|<Version>${version}</Version>|" \
		"${project_file}"
}

main()
{
	if (( $# != 1 ))
	then
		echo "Usage: scripts/release.sh <version>, e.g. 0.2.0 or 0.2.0-rc.1" >&2
		exit 2
	fi

	local version="$1"
	local tag="v${version}"

	if [[ ! "${version}" =~ ${version_pattern} ]]
	then
		echo "Invalid version: ${version}. Expected e.g. 0.2.0 or 0.2.0-rc.1, without a leading v." >&2
		exit 2
	fi

	local script_directory
	script_directory="$(dirname "${BASH_SOURCE[0]}")"
	cd "${script_directory}/.."

	local current_branch
	current_branch="$(git branch --show-current)"

	if [[ "${current_branch}" != "${release_branch}" ]]
	then
		echo "Releases are created from ${release_branch}, current branch: ${current_branch:-detached HEAD}" >&2
		exit 1
	fi

	local uncommitted_changes
	uncommitted_changes="$(git status --porcelain)"

	if [[ -n "${uncommitted_changes}" ]]
	then
		echo "The working tree has uncommitted changes:" >&2
		echo "${uncommitted_changes}" >&2
		exit 1
	fi

	git fetch --tags origin

	local local_commit
	local remote_commit
	local_commit="$(git rev-parse HEAD)"
	remote_commit="$(git rev-parse "origin/${release_branch}")"

	if [[ "${local_commit}" != "${remote_commit}" ]]
	then
		echo "${release_branch} is not in sync with origin/${release_branch}" >&2
		exit 1
	fi

	local existing_tag
	existing_tag="$(git tag --list "${tag}")"

	if [[ -n "${existing_tag}" ]]
	then
		echo "Tag ${tag} already exists" >&2
		exit 1
	fi

	local current_version
	current_version="$(read_project_version)"

	if [[ -z "${current_version}" ]]
	then
		echo "Could not read <Version> from ${project_file}" >&2
		exit 1
	fi

	if [[ "${current_version}" == "${version}" ]]
	then
		echo "${project_file} already has version ${version}, tagging the current commit"
	else
		echo "Changing version from ${current_version} to ${version}"
		write_project_version "${version}"
		git commit \
			--message "chore: release ${tag}" \
			-- \
			"${project_file}"
	fi

	git tag \
		--annotate \
		--message "${tag}" \
		"${tag}"

	echo
	echo "Created tag ${tag}. Push it to start the release:"
	echo "  git push --atomic origin ${release_branch} ${tag}"
}

main "$@"
