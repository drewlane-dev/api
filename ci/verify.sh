#!/usr/bin/env bash
# The contract between this app and the framework's build-all workflow.
#
# The framework repo invokes this and nothing else — it does not know this app is
# .NET, that it uses xunit, or that its tests need Docker. Change how this app is
# verified by changing this file; the framework workflow stays untouched.
#
# Runs identically in this repo's own CI and in a framework-triggered run. The only
# difference is which framework DLLs are sitting in ./framework-lib.
set -euo pipefail

echo "framework DLLs under test:"
ls -la framework-lib/

dotnet test
