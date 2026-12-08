# Protected installation acceptance

Elevated CI creates a disposable administrator/SYSTEM-only directory and a non-executable byte fixture with an explicit protected file ACL. Handle-based file ACL inspection, inventory and digest checks are exercised, including rejection of a file writable by Users. No actual helper installation, publisher signing, launch or production paths are involved. Trusted ancestor validation and production release credentials remain prerequisites. Apply remains disabled.
