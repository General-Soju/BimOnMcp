# BimOn MCP 1.2.0 · 2026-12-20

## Changes

- AutoCAD and Navisworks script help now reflects actual transaction handling. AutoCAD provides a document lock. A script must finish and dispose its own transactions. A change in the active count produces an uncertain outcome. A matching count alone cannot establish correct disposal of every object.
- Use `BIMON` or `BIMONAI` to toggle the AutoCAD palette and `BIMONDIAG` to check startup. The separate startup log can contain local paths or exception messages. Review it before sharing.
- The dedicated Revit parameter edit, AutoCAD entity edit and Navisworks clash approval check the value in memory after the change. A mismatched readback means the outcome is uncertain. Check the document before any retry. Generic scripts still need explicit verification. Saving is a separate action.
- The queue checks the start deadline again when dispatching a job. Start limits do not interrupt a running script. Interrupted writes are never replayed automatically.
- Job log schema 2 records source tool and host operation separately, start deadline, queue and execution duration, script stage timings when available, exception type, failure stage, verification and transaction counts. The bridge labels synthetic work with `BIMON_TEST_RUN=1`. Missing provenance may indicate older clients. No script source, results, model paths or exception messages are included in job records.
- Logs are local at `%LOCALAPPDATA%\BimOnAI\logs\<product>-jobs`. Each transition is appended and closed before proceeding. On startup, unfinished records for exited host processes are marked unknown. This is best-effort auditing, subject to retention, disk availability and file limits. It does not restore edits or recover unsaved documents.

## Live checks

The same final plugin binaries were used in both packages. Each bridge was built separately and called via MCP stdio on each host. Test scripts also exercised the pinned host pipes on disposable fixtures.

| Host | 2025 | 2026 | 2027 |
|---|---|---|---|
| Revit build | 25.2.0.38 | 26.4.10.51 | 27.0.20.10 |
| Dynamo status version | 3.2.1.5375 | 3.6.2.4355 | 27.0.0.3904 |
| AutoCAD API | 25.0 | 25.1 | 26.0 |
| Navisworks Manage API | 22.0 | 23.0 | 24.0 |

- Revit and AutoCAD ran on .NET 8.0.23 for 2025 and 2026 and .NET 10.0.10 for 2027. Navisworks ran on .NET Framework 4.8. Dynamo versions are reported by the adapter and can reflect the integration assembly.
- Revit created one wall after duplicate submission, rolled back an intentional error, updated the comments parameter, confirmed its value and saved the RVT. Both bridges also checked source attribution on translated Revit queries.
- Dynamo rejected editing in automatic mode. In manual mode a four-node slider, code block, Python and Watch graph evaluated 3 × 2 + 1 to 7 on each release.
- AutoCAD created one circle, changed its color, saved a DWG and read the radius and color back from disk. The 2026 and 2027 hosts each completed 150 transaction checks including 15 deliberately raised script exceptions. No residual count change or process crash occurred. These checks used deterministic cleanup and did not reproduce the earlier access violation.
- Navisworks opened and appended the DWG, rejected stale revisions, saved and reopened an NWF, and tested approval on a synthetic clash. The initial 2025 test had an escaped path and a premature success check. The test harness was corrected and the case passed on rerun. This does not certify geometric clash detection.
- A separate Revit 2027 test delayed dispatch for three seconds. Each bridge correctly expired a one-second start deadline and a subsequent job ran successfully. A test child exited mid-job on both .NET 8 and Framework 4.8. The next audit startup recorded an unknown outcome exactly once.
- Installer contents were extracted and compared to the tested bridge and host payload. No installer UI, real customer project, every patch release, or client account setup was tested. Client registration tests used isolated configuration directories.

Public installer SHA-256

    81FA6A2C23CCEBCF2F976154034FE7555C051FA50CDC4D5484F2C2CA5A2E8A9D
