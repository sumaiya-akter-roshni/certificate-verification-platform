# Development Workflow

**Project:** Secure Digital Certificate Verification Platform
**Document:** 06 — How work is planned, written, tested, reviewed and merged
**Board:** [GitHub project board](https://github.com/users/sumaiya-akter-roshni/projects/1)

Every change follows the same path: **issue → branch → commits → pull request → checks → merge → card moves to Done**. Nothing goes into `main` without a pull request and passing tests. There is no automatic build yet ([issue #30](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30)), so everyone runs the tests on their own computer. Set-up, commands and settings are in [CONTRIBUTING.md](CONTRIBUTING.md).

---

## 1. The path of one task

```mermaid
flowchart LR
    A["Pick a card<br/>(Todo)"] --> B["Move to<br/>In Progress"]
    B --> C["Create branch<br/>feature/6-approve"]
    C --> D["Write tests,<br/>then code"]
    D --> E["Push and open<br/>pull request"]
    E --> F{"Tests pass and<br/>DoD checklist done?"}
    F -- no --> D
    F -- yes --> G["Squash merge<br/>into main"]
    G --> H["Issue closes,<br/>card → Done"]
```

1. **Pick** the next card from the current sprint's Todo column. Only one card In Progress at a time.
2. **Branch** from the latest `main` (section 2).
3. **Write the test first**, watch it fail, then write the code that makes it pass (section 5).
4. **Push and open a pull request.** The description says `Closes #6`. The PR template fills in the Definition of Done checklist.
5. **Checks:** run `dotnet build` and `dotnet test` on your computer and fix what fails. Later, GitHub Actions will do this on every pull request and also check coverage ([issue #30](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/30)).
6. **Review:** go through the PR diff line by line on GitHub, as if someone else wrote it. Tick the checklist.
7. **Squash merge.** The branch is deleted, issue #6 closes, and its card moves to Done on its own.

---

## 2. Branches

The project uses **GitHub Flow**: one long-lived branch, `main`, which is always working. Everything else is a short branch that lives for one card.

| Branch | Used for | Example |
|---|---|---|
| `main` | Always builds and passes tests. No direct push, no force push. | — |
| `feature/<issue>-<short-name>` | A user story | `feature/6-approve-certificate` |
| `fix/<issue>-<short-name>` | A bug | `fix/42-gpa-rounding` |
| `chore/<issue>-<short-name>` | Setup, tooling, CI | `chore/30-ci-pipeline` |
| `docs/<short-name>` | Documents only | `docs/api-design` |

Rules:
- One branch = one issue. Small branches are merged within a few days.
- Update from `main` before opening the PR (`git pull --rebase origin main`).
- Delete the branch after merging (GitHub does it automatically).
- The repository allows **squash merge only** and deletes merged branches automatically.
- GitHub enforces "no direct push to `main`" only on public repositories or with GitHub Pro (free for students through the GitHub Student Developer Pack). Until then the rule is followed by hand.

---

## 3. Commit messages

[Conventional Commits](https://www.conventionalcommits.org/) format:

```text
<type>: <what changed, in present tense, under 72 characters>

<optional: why, in a few lines>
```

| Type | Use for |
|---|---|
| `feat` | New behaviour for a user (`feat: approve certificate and sign it`) |
| `fix` | A bug fix (`fix: reject GPA above 5.00 in bulk upload`) |
| `test` | Tests only |
| `refactor` | Code change with no change in behaviour |
| `docs` | Documents and README |
| `chore` | Build, packages, settings |
| `ci` | GitHub Actions workflows |
| `perf` | Faster, same behaviour |

The issue link goes in the **pull request** description (`Closes #6`), not in every commit.

---

## 4. Definition of Ready (before a card is started)

A card can move to In Progress only when:

- [ ] The user story and acceptance criteria are clear, with no open question blocking it.
- [ ] The screens it needs are in the wireframes (or are not needed).
- [ ] The API endpoints it needs are in [05_API_Design.md](05_API_Design.md).
- [ ] Cards it depends on are Done.

## 5. Definition of Done (before a card is closed)

A card is Done only when **all** of these are true. The same list is in the pull request template.

**Works**
- [ ] Every acceptance criterion in the issue is met and ticked.
- [ ] Tested by hand in the running app (portal or mobile), not only by tests.

**Tested**
- [ ] Unit tests for the new rules (Domain, Application).
- [ ] Integration test for each new or changed endpoint (real SQL Server via Testcontainers).
- [ ] All tests pass (in CI, once it exists); line coverage of changed projects ≥ 80%.

**Safe**
- [ ] Every new endpoint has the right role policy; public endpoints return public fields only.
- [ ] Input is validated (FluentValidation) and errors use Problem Details.
- [ ] No secrets, connection strings or keys in the code or in commits.
- [ ] Important actions write to the audit log.

**Clean**
- [ ] Build has no warnings (warnings are errors).
- [ ] No commented-out code, no `Console.WriteLine` debugging, no `TODO` without an issue number.
- [ ] Methods under ~50 lines, files under ~800 lines.
- [ ] Documents updated if the API, database or a screen changed (OpenAPI, ERD, wireframe notes).

**Merged**
- [ ] Pull request reviewed line by line, squash-merged into `main`, branch deleted.

---

## 6. Testing strategy

| Level | What it tests | Tools | Runs |
|---|---|---|---|
| **Unit** | Domain rules (status changes, maker–checker), validators, canonical JSON and signature code, ledger hash chain. No database, no network. | xUnit with plain `Assert` | Every build, seconds |
| **Integration** | API endpoints end to end with a real SQL Server in Docker: auth, roles, transactions, constraints and triggers from the ERD. | WebApplicationFactory, Testcontainers | Every PR, ~1–2 min |
| **Contract** | Known test vectors: a fixed certificate must always produce the same canonical bytes, hash and a signature that verifies. The API and the mobile app run the same vectors. | xUnit | Every build |
| **End-to-end** | The main user journeys in a real browser: issue → approve → verify Authentic; revoke → verify Revoked; edit DB row → verify Tampered. | Playwright (planned) | By hand today |
| **Manual** | Mobile app on a real phone: camera scan, offline mode, bad QR messages. | Android phone / emulator | Before each sprint review |
| **Security** | Dependency vulnerability scan; secrets scan. | `dotnet list package --vulnerable`. Secrets scan: planned | By hand today |

The most important tests are the **tamper tests**: change one character in a QR payload, change one field in the database, change one ledger row — each must be caught. They are the proof that the system works without blockchain.

Coverage target: **80%** lines overall, and **100%** for the `Verification` library and the Domain rules.

---

## 7. Sprints

| Item | How |
|---|---|
| Length | 2 weeks (dates set on the milestones once the submission deadline is known). |
| Planning | Start of sprint: choose cards for the milestone, check each is Ready. |
| Daily | Move cards; one card In Progress at a time. |
| Review | End of sprint: demo what is Done (to the teacher if possible), tag a release `v0.<sprint>.0`. |
| Retro | Three lines in the milestone description: what went well, what did not, what to change. |

---

## 8. Local setup rules

- **.NET 10 SDK**, Visual Studio 2026 or Rider, Docker Desktop.
- Secrets in **user secrets** (`dotnet user-secrets`) or environment variables, never in `appsettings.json`.
- `Nullable` enabled and `TreatWarningsAsErrors` on in every project (set once in `Directory.Build.props`).
- Run `dotnet format` before committing. There is no `.editorconfig` yet, so it uses the standard .NET rules.
