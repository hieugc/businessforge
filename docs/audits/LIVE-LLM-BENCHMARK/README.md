# Live LLM Benchmark & Skill Effectiveness Audit

**Overall Verdict**: `PARTIAL_PASS` (Gemini live API + PostgreSQL 17 persistence **PASS**; Groq live API **BLOCKED** pending `GROQ_API_KEY`).

## 1. Provider Health
| Provider | Model ID | Env Var | Status | Result |
|---|---|---|---|---|
| **Gemini** | `gemini-3.5-flash-lite` | `GEMINI_API_KEY` | **PASS** | `15/15` live inferences succeeded (`HTTP 200`), `ProviderReported` usage |
| **Groq** | `llama-3.3-70b-versatile` | `GROQ_API_KEY` | **BLOCKED** | `MissingCredentials` (`HTTP 422`), zero mocked fallback |

## 2. Benchmark Results (5 Scenarios × 3 Skill Modes, PostgreSQL 17)
- **Total Persisted Runs**: `15` (reloaded via `GET /api/evaluation/runs`, `GET /api/evaluation/comparison`, `GET /api/evaluation/skills`)
- **Total Tokens (`ProviderReported`)**: `6,877` (`2,098` prompt + `4,779` completion)
- **Total Estimated Cost**: `\$0.002121`
- **Average Weighted Score**: `92.78` (`100%` accepted, `0` critical failures, `5741.5 ms` avg latency)

### Skill Effectiveness
| Skill Mode | Runs | Pass Rate | Avg Weighted Score | Avg Tokens | Avg Duration (ms) |
|---|---:|---:|---:|---:|---:|
| `None` | 5 | 100% | 94.36 | 436 | 5565.0 |
| `SingleRelevant` | 5 | 100% | 92.88 | 453 | 6939.4 |
| `MultipleRelevant` | 5 | 100% | 91.09 | 487 | 4720.2 |

## 3. Evidence Receipts
- [provider-health.json](provider-health.json)
- [benchmark-results.json](benchmark-results.json)
- [skill-effectiveness.json](skill-effectiveness.json)
- [token-accounting.json](token-accounting.json)
- [acceptance-receipt.json](acceptance-receipt.json)

## 4. Remaining Blocker
- Set `GROQ_API_KEY` in `.env.local` or shell environment and re-run `POST /api/evaluation/runs/execute-live` with `modelId: "llama-3.3-70b-versatile"` to complete multi-provider live comparison.
