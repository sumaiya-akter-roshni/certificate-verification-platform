## What this changes

<!-- One or two sentences. -->

Closes #

## How I tested it

<!-- Tests added, and what I checked by hand in the running app. -->

## Definition of Done

**Works**
- [ ] Every acceptance criterion in the issue is met and ticked
- [ ] Tested by hand in the running app

**Tested**
- [ ] Unit tests for new rules
- [ ] Integration test for each new or changed endpoint
- [ ] CI green, coverage of changed projects >= 80%

**Safe**
- [ ] Role policy on every new endpoint; public endpoints return public fields only
- [ ] Input validated, errors use Problem Details
- [ ] No secrets, keys or connection strings in code
- [ ] Important actions write to the audit log

**Clean**
- [ ] No build warnings, no debug output, no TODO without an issue number
- [ ] Docs updated if the API, database or a screen changed
