# MYT-3108 notes

## What the agent proposed

The AI agent parameterized `memberId`, `text`, and `offset` in `ClaimsRepository.Search`, which closed the original `' OR 1=1 --` injection in the `WHERE` clause, and defaulted `sortDir` to `"ASC"` or `"DESC"`. However, its fix had three major flaws:

1. **Unresolved SQL injection in `ORDER BY` (CWE-89 / CWE-184):** The agent used a weak denylist (`Replace("'", "").Replace(";", "")`) on `sortBy` and still interpolated it directly into `ORDER BY {column} {direction}`. Payloads without quotes or semicolons (such as `amount, (SELECT name FROM members)`) and unexposed column names (such as `submitted_at`) were still accepted and executed.
2. **Broken product requirements:** The agent stripped apostrophes from `text` (`Replace("'", "")`) as unnecessary "defense in depth" and removed `%...%` substring matching in favor of exact `LIKE @text`, breaking searches for `"O'Brien"` and case-insensitive substring queries like `"dental"`.
3. **Unescaped `LIKE` wildcards:** Passing raw user input directly to `LIKE @text` allowed `%` and `_` to act as wildcards (e.g., `"100%"` matched `"Copay 100 dollars"` as well as `"Copay 100% covered"`).

## What I changed and why

1. **Strict allowlist for `sortBy` and `sortDir` (`src/Claims/ClaimsRepository.cs`):** Replaced the denylist sanitization with `switch` expressions mapping only the allowed contract values (`"date"` -> `"submitted_at"`, `"amount"` -> `"amount"`, `"status"` -> `"status"`, and `"asc"`/`"desc"` -> `"ASC"`/`"DESC"`). Any other value—including SQL injection payloads or internal column names—throws `ArgumentException`. Only hardcoded SQL identifiers ever reach `ORDER BY`.
2. **Safe parameterized substring search with `LIKE` escaping (`src/Claims/ClaimsRepository.cs`):** Removed apostrophe stripping so names like `"O'Brien"` work safely via SQL parameterization. Escaped `\`, `%`, and `_` using `string.Replace` (no regex, no new NuGet packages), wrapped the parameter in `%...%`, and added `ESCAPE '\'` to the `LIKE` clauses so substring matching works case-insensitively while literal wildcards like `"100%"` match only literal characters.
3. **Pagination guard (`src/Claims/ClaimsRepository.cs`):** Added a non-negative check on `page` (`ArgumentOutOfRangeException`) and computed `OFFSET` using `(long)page * 20` to avoid integer overflow while preserving the exact `Search` method signature.
4. **Regression and security tests (`tests/Claims.Tests/MyTests.cs`):** Added 8 test cases verifying `sortBy` SQLi and internal-column rejection, `sortDir` validation, case-insensitive substring matching (`"dental"`), apostrophe handling (`"O'Brien"`), and literal `LIKE` wildcard escaping (`"100%"`).

## Evidence

- `dotnet test tests/Claims.Tests --filter "FullyQualifiedName~Claims.Tests.MyTests"` passed **8/8** tests on the fixed code.
- Running the same 8 tests against `check/agent_version` caught **8/8** failures on the agent's version.
- `dotnet test tests/Claims.Tests` passed 11/12 total; the only failing test is `AgentTests.Search_ExactMatchOnly_BlocksWildcardEnumeration`, which explicitly asserted the agent's broken exact-match behavior (contradicting `FINDING.md`).
- `dotnet run --project check` confirmed:
  - **T1 Sorting:** `4/4 checks pass`
  - **T2 Search:** `4/4 checks pass` (`"100%"` literal match: `yes`)
  - **T3 Your tests:** `8/8` pass on fixed code, `8 of 8` catch the agent's version
  - **T4 Notes:** `3/3 sections written`
