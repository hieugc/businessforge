# Technology and documentation compatibility

| Concern | Version authority | Primary documentation |
| --- | --- | --- |
| .NET/C#/ASP.NET and EF | [global.json](../../global.json), [central packages](../../Directory.Packages.props) and NuGet locks | [Microsoft Learn .NET](https://learn.microsoft.com/dotnet/), [ASP.NET Core](https://learn.microsoft.com/aspnet/core/), [EF Core](https://learn.microsoft.com/ef/core/) |
| Studio React, Vite and pnpm | [Studio package](../../src/BusinessForge.Studio/package.json), its pnpm lock and [Node selection](../../scripts/quality/node22.sh) | [React](https://react.dev/), [Vite](https://vite.dev/), [MDN](https://developer.mozilla.org/) |
| PostgreSQL | running server major and repo ops config, not the client version | [PostgreSQL](https://www.postgresql.org/docs/) |
| Accessibility/security | repo spec/quality baseline | [WCAG 2.2](https://www.w3.org/TR/WCAG22/), [OWASP ASVS](https://owasp.org/www-project-application-security-verification-standard/) |

Before applying an unfamiliar API, record the pinned local version, primary documentation version/link and check date. If guidance conflicts, use the repo contract and verified version; note the discrepancy rather than upgrade. No toolchain, dependency or architecture changes as a side effect of loading a skill.
