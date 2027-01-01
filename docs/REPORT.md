# Package Manager — Project Report

## 1. Problem statement
Design and implement a minimal but working **package manager** to demonstrate core systems concepts.

## 2. Objectives
- Implement a runnable core prototype
- Provide reproducible execution (`./run.sh`) and tests (`./test.sh`)
- Document design decisions and limitations

## 3. Architecture / Design
A tiny package manager with registry, dependency resolution, install/remove, and local package DB.

### Key components
- Main implementation: `Program.cs` (`Project.csproj` project file)
- Test harness: `tests/test_smoke.sh` (shell-based, black-box, runs `test.sh`)
- Executable entrypoints: `run.sh`, `test.sh`, `Makefile`

## 4. Implementation details
- Language/runtime: C# / .NET 10 (standard library / BCL only)
- Requirements: .NET 10 SDK
- Approach: small, readable, dependency-light implementation suitable for coursework demonstration.
- Deterministic demo output included for verification.

## 5. Testing
- Smoke test runs the demo and verifies successful exit (exit code 0).
- Manual run: `./run.sh`

## 6. Limitations
- Minimal/educational scope (not production hardened)
- Some edge cases and full feature sets are intentionally out of scope

## 7. Future work
- Extend feature completeness
- Add more unit tests and edge-case coverage
- Add CI workflow

## 8. How this meets university project expectations
- Clear problem statement and objectives
- Working implementation
- Reproducible run/test commands
- Documentation (README + report)
- Version-controlled repository
