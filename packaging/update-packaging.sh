#!/usr/bin/env bash
# Renders the package-manager templates in this directory for a release.
# Templates are never modified in place; output goes to <output-dir>.
set -euo pipefail

usage="Usage: update-packaging.sh <version> <artifacts-dir> <output-dir> <source-tarball-sha256>"
VERSION="${1:?$usage}"
ARTIFACTS_DIR="${2:?$usage}"
OUTPUT_DIR="${3:?$usage}"
SOURCE_SHA256="${4:?$usage}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

VERSION="${VERSION#v}"

compute_sha256() {
    if command -v sha256sum &>/dev/null; then
        sha256sum "$1" | awk '{print $1}'
    else
        shasum -a 256 "$1" | awk '{print $1}'
    fi
}

WIN_X64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-win-x64.zip")
WIN_ARM64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-win-arm64.zip")
LINUX_X64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-linux-x64.tar.gz")
LINUX_ARM64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-linux-arm64.tar.gz")
OSX_X64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-osx-x64.tar.gz")
OSX_ARM64_SHA256=$(compute_sha256 "${ARTIFACTS_DIR}/mdterm-osx-arm64.tar.gz")

echo "Rendering packaging templates for ${VERSION}"
echo "  win-x64:     ${WIN_X64_SHA256}"
echo "  win-arm64:   ${WIN_ARM64_SHA256}"
echo "  linux-x64:   ${LINUX_X64_SHA256}"
echo "  linux-arm64: ${LINUX_ARM64_SHA256}"
echo "  osx-x64:     ${OSX_X64_SHA256}"
echo "  osx-arm64:   ${OSX_ARM64_SHA256}"
echo "  source:      ${SOURCE_SHA256}"

for dir in winget scoop chocolatey homebrew snap aur; do
    while IFS= read -r -d '' template; do
        rel="${template#"${SCRIPT_DIR}/"}"
        mkdir -p "${OUTPUT_DIR}/$(dirname "$rel")"
        sed \
            -e "s/VERSION_PLACEHOLDER/${VERSION}/g" \
            -e "s/SHA256_PLACEHOLDER/${SOURCE_SHA256}/g" \
            -e "s/SHA256_WIN_PLACEHOLDER/${WIN_X64_SHA256}/g" \
            -e "s/SHA256_WIN_ARM64_PLACEHOLDER/${WIN_ARM64_SHA256}/g" \
            -e "s/SHA256_LINUX_PLACEHOLDER/${LINUX_X64_SHA256}/g" \
            -e "s/SHA256_LINUX_ARM64_PLACEHOLDER/${LINUX_ARM64_SHA256}/g" \
            -e "s/SHA256_X64_PLACEHOLDER/${OSX_X64_SHA256}/g" \
            -e "s/SHA256_ARM64_PLACEHOLDER/${OSX_ARM64_SHA256}/g" \
            "$template" > "${OUTPUT_DIR}/${rel}"
    done < <(find "${SCRIPT_DIR}/${dir}" -type f -print0)
done

if grep -rl "PLACEHOLDER" "${OUTPUT_DIR}"; then
    echo "error: unrendered placeholders remain in the files above" >&2
    exit 1
fi

echo "Rendered packaging to ${OUTPUT_DIR}"
