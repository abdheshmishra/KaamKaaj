# WorkerMarketplace

Internal project name for a Nepal-first service marketplace connecting customers with verified
individual workers and registered service companies (Kathmandu Valley pilot). Public brand: undecided.

**Current state:** Phase 0 (project setup). No application code yet.

## Layout
```
Backend/          ASP.NET Core modular monolith (WorkerMarketplace.API / Application / Core / Infrastructure / Tests) — Phase 2+
Frontend/         customer-web, worker-web, admin-web (React + Vite + TS), mobile-app (Expo) — Phase 5+
Database/         Scripts/ (reviewed SQL), SeedData/ (reference data)
Documentation/
  00_Project_Baseline/  Baseline PDF + living control files (start here)
  01_Requirements/      SRS
  02_Architecture/
  03_UX_Design/         Design system, screen inventory, wireframes
  04_Database/          DATABASE_SCHEMA.md
  05_API/               API_CONTRACT.md
  06_Testing/
  07_Deployment/        ENVIRONMENT_SETUP.md
  08_Progress/
```

## Start here
1. `Documentation/00_Project_Baseline/SESSION_HANDOVER.md`
2. `Documentation/00_Project_Baseline/PROJECT_CONTEXT.md`
3. `Documentation/00_Project_Baseline/ROADMAP.md`

## Prerequisites
See `Documentation/07_Deployment/ENVIRONMENT_SETUP.md`.

## Repository
GitHub (private): https://github.com/abdheshmishra/KaamKaaj

## Branches
- `main` — stable, reviewed state.
- `develop` — integration branch; feature branches `feature/<phase>-<short-name>` merge here.
