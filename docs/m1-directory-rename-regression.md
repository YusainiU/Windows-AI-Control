# Native directory rename regression

Maintainer output at 1673b9bda394b3dcf32ac4731b7ed6e826d5555e: warning-free build, prior C# fixtures passed, directory rename unexpectedly succeeded while attribute-only handle held. Junction and PowerShell tests not reached. Add FILE_LIST_DIRECTORY to requested access so normal sharing checks apply; retain no-delete sharing and original rename assertion. This is a proposed correction, not verified protection. Native and CI retest required. No production boundary or privileged operations enabled.
