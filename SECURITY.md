# Security policy

## Supported versions

Only the latest release of MicNap gets security fixes.

## Reporting a vulnerability

Please **don't** open a public issue for security problems.

Report them privately through GitHub instead: in this repository, open the **Security** tab and click **Report a vulnerability**. Only the maintainer can see the report.

Please include:

- what the problem is and what an attacker could do with it;
- the steps to reproduce it;
- the MicNap and Windows versions you used.

You'll get an answer as soon as possible, usually within a week. Once the problem is fixed and a new version is out, you'll be credited in the release notes, unless you prefer not to be.

## What MicNap is designed to do

Useful context when looking for problems:

- MicNap runs as the normal user and never asks for administrator rights.
- It never connects to the network.
- It only writes under the current user's profile (`%LOCALAPPDATA%\Programs\MicNap`, the Start menu folder and `HKEY_CURRENT_USER`).
- Release builds are produced by GitHub Actions from the tagged source code.
