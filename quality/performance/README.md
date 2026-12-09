# Optional performance measurements

This package is not part of pre-commit, pre-push, CI or the application runtime.
Use an isolated development server or reuse the one already running. No
measurement command launches Studio or Control API, changes databases, or
installs global packages.

- Frontend: pinned [Playwright](https://playwright.dev/docs/browsers) and
  [Web Vitals](https://github.com/GoogleChrome/web-vitals), both Apache-2.0.
  The installer checks the exact resolved frontend licenses against the
  shared policy. It reuses an installed Chrome with a fresh profile per run.
- Backend: pinned Microsoft [dotnet-counters](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-counters)
  (MIT) in a local tool manifest. The tool samples an explicit .NET process.

From the repository root, after starting the local application separately:

~~~bash
bash scripts/quality/performance.sh install
bash scripts/quality/performance.sh frontend http://127.0.0.1:5173 /tmp/businessforge-studio.json 3
bash scripts/quality/performance.sh list
API_PID=12345 # Replace this example with the ControlApi PID shown above.
bash scripts/quality/performance.sh backend "$API_PID" /tmp/businessforge-api.json 15
~~~

Compare frontend reports with the same Chrome version, viewport, URL and
build mode (prefer production preview). The JSON includes raw cold runs
and medians for TTFB, FCP, LCP and CLS. This is a short, unauthenticated
lab measurement, not field data or a measurement of INP. Missing metrics
are null, not zero.

Run a representative, read-only local API scenario during the backend
capture. Compare request activity, CPU, allocations, heap/GC and runtime
counters under the same workload. An idle sample tests attachment only; it
does not establish API throughput or latency under load. Keep the reports
out of Git. There are no regression thresholds until a baseline is agreed.
