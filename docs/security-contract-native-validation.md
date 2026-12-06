# Native security contract validation

Maintainer-provided Windows console output confirms commit 857efa5295c5bd1b851f94b97d1ace69cadbe982 built successfully for net10.0 in Release configuration (1.4 seconds), and `dotnet run --project security/SecurityContract --configuration Release --no-build -- --self-test` printed `Security contract self-tests passed (no privileged operations)`. Both exit-code guards passed. Exact SDK patch version was not supplied.

This validates the initial request parser and ephemeral HMAC fixture tests only. No protected storage, persistent key management, authenticated journal integration, elevation, registry writes or Windows enforcement was tested. GUI Apply remains disabled.
