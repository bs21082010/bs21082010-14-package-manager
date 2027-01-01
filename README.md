# Package Manager (14)

A tiny package manager with registry, dependency resolution, install/remove, and local package DB.

## Project info
- **Author:** bs21082010
- **Project ID:** 14-package-manager
- **Category:** University-grade mini systems project
- **Language:** C# / .NET 10

## GitHub repository
https://github.com/bs21082010/bs21082010-14-package-manager

## Repository structure
- Source code: `Program.cs`
- Project file: `Project.csproj`
- `run.sh` / `test.sh` — executable entrypoints
- `Makefile` — `make build`, `make run`, `make test`, `make clean`
- `docs/REPORT.md` — design report (problem, design, testing)
- `tests/` — automated smoke test (`test_smoke.sh`)

## How to run
```sh
./run.sh
```

## How to test
```sh
./test.sh
# or
make test
```

## Requirements
- .NET 10 SDK

## Notes
- Educational implementation focused on clarity and core concepts.
- See `docs/REPORT.md` for architecture, limitations, and future work.
