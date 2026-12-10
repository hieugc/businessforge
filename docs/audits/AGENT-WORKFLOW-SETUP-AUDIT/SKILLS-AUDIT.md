# Audit skill

Quét **28 repo entry points**, gồm 26 tệp trên HEAD và hai mode mới trong worktree. `verify-skill-pack.sh` kiểm 9 mục BusinessForge và 12 mục external pin, cùng tên trùng và links. Bảy entry legacy còn lại được đọc để phân loại. Skill pointer, pin và license upstream là provenance. Sử dụng thật cần ghi mode, input và kết quả case. [Router](../../engineering-guidelines/README.md) · [Registry nguồn](../../engineering-guidelines/skill-registry.md) · [Evaluation](../../engineering-guidelines/skill-evaluation.md)

Mỗi hàng chỉ ra phạm vi được dùng và test/case có thể tái hiện. Purpose và trigger lấy từ SKILL.md. Local v1 là nhóm bảy skill canonical trong registry. Repo-authored không suy ra license riêng. Hai mode mới chưa có version đã commit. License và pin cụ thể của 12 mục imported đến từ `UPSTREAM.txt` và `LICENSE` cùng thư mục với entry point.

| Skill | Workflow | Trigger | Input → Output | Tools, dependencies và tiêu chí | Source, version và license | Test evidence | Status và gap |
|---|---|---|---|---|---|---|---|
| [bf-review](../../../.agents/skills/bf-review/SKILL.md) | BUILD | Review assigned BusinessForge task and check its local receipts. | Candidate diff + local receipt → review findings | Engine validate; scope, test oracle và publication independence | Repo local, no individual license declaration | V12 thực thi validate; agent role chưa độc lập | **IMPLEMENTED_NOT_VERIFIED**. Legacy trùng Quality/review. Không có evidence schema hoặc reviewer identity |
| [bf-task](../../../.agents/skills/bf-task/SKILL.md) | BUILD | Prepare an existing BusinessForge task in the shared workspace. | Task named → contract, discovery, claim, reserved paths | Pipeline triage/doctor/init/claim/discover, AGENTS; không reopen DONE | Repo local, no individual license declaration | V03/V11 kiểm commands | **IMPLEMENTED_NOT_VERIFIED**. Alias. Spec/status phải đi read-only |
| [building-components](../../../.agents/skills/building-components/SKILL.md) | SPEC/BUILD theo scope | Use when selected by the BusinessForge router. Component contracts, state, accessibility and tokens only; no npm/registry publication. | Shared component requirements → state/token/a11y contract | Docs reference; semantic API và keyboard variants | `0861fbcf`, Apache-2.0. [Upstream](https://github.com/vercel/components.build/tree/0861fbcfe4f78c50eaafc202f5fb7661d641ddff/skills/building-components) | V04 structural; V10 chỉ xác minh tool UI | **IMPLEMENTED_NOT_VERIFIED**. Optional. Chưa có component skill eval |
| [businessforge-build](../../../.agents/skills/businessforge-build/SKILL.md) | BUILD | Run BusinessForge BUILD mode for an explicitly selected implementation from a grounded specification, or recover an existing assigned run. Do not use for spec-only or status requests. | Approved exact SpecRef → plan, receipt, findings/handoff | Triage, claim, compile, RED/GREEN, runtime verification | Repo local, untracked snapshot, no individual license declaration | V14 guided plan và mismatch stop; V12 tái hiện gate gap | **PARTIAL**. chưa auto activation hoặc enforcement |
| [businessforge-code-generation](../../../.agents/skills/businessforge-code-generation/SKILL.md) | SPEC/BUILD theo scope | Use when changing Business Definitions, Business IR, compiler or registry, Architecture Profile, templates, emitters, GenerationPlan, deterministic regen, build orchestration or ZIP artifacts. | Approved IR/profile/template → deterministic owned output và evidence | ModelGen/Engine, pinned templates; Library ZIP example, Custom byte canary | Repo local, pack v1, no individual license declaration | V14 source trace và artifact check; generation NotRun | **IMPLEMENTED_NOT_VERIFIED**. Scope phải phân biệt Flow, Workflow và GenerationPlan |
| [businessforge-data-engineering](../../../.agents/skills/businessforge-data-engineering/SKILL.md) | SPEC/BUILD theo scope | Use when working on BusinessForge PostgreSQL, EF Core/Npgsql schema, relationships, indexes, migrations, query shape, isolation, transactions, or concurrency. | DB contract/query → SQL, isolation/rollback/validation plan | EF/Npgsql, PostgreSQL fixture; workspace scope, migration review | Repo local, pack v1, no individual license declaration | V03 prompt DB và V09 setup fail | **PARTIAL**. chưa có live DB proof |
| [businessforge-defensive-review](../../../.agents/skills/businessforge-defensive-review/SKILL.md) | SPEC/BUILD theo scope | Use when reviewing first-party BusinessForge source for security controls or defensive assurance of AI and MCP boundaries. | First-party auth/tool boundary → findings và regression plan | OWASP-derived guidance, scoped source/tests; severity theo impacts | Repo local, pack v1, no individual license declaration | V05 MCP included; skill eval SK-SEC-01 NotRun | **IMPLEMENTED_NOT_VERIFIED**. Reviewed scope, no activation proof; upstream CC-BY-4.0 |
| [businessforge-dotnet-architecture](../../../.agents/skills/businessforge-dotnet-architecture/SKILL.md) | SPEC/BUILD theo scope | Use when designing or reviewing a C# or ASP.NET Core BusinessForge API, typed interface, use case, worker, validation, DI composition, or runtime boundary. | API/port/use case → typed signature, error và test | SDK, current endpoint, dependency direction; example pinned job | Repo local, pack v1, no individual license declaration | V05/V06 build, V14 typed read-only comparison | **PARTIAL**. không chứng minh refactor hoặc drift gate tự động |
| [businessforge-fullstack](../../../.agents/skills/businessforge-fullstack/SKILL.md) | SPEC/BUILD theo scope | Plan, implement, or review a BusinessForge feature across Business Definition or IR, ASP.NET Core, PostgreSQL, and React Studio. Use when changing a model, API, generated starter, or Studio workflow. | Approved cross-layer contract → thin implementation plan và proof | IR/EF/OpenAPI/Studio integration, reuse/acceptance | Repo local, no individual license declaration | V14 guided plan; generated app loop NotRun | **IMPLEMENTED_NOT_VERIFIED**. Legacy umbrella, không nạp trùng cả canonical pack |
| [businessforge-pipeline](../../../.agents/skills/businessforge-pipeline/SKILL.md) | SPEC/BUILD theo scope | Use the shared task kit before planning or implementing BusinessForge features and recording local verification. Use for "làm tasks", "continue", a named task/spec, or status and task-count requests. | Intent/task/state → selected route, scope/check receipts | Bash + .NET Engine, queue + Git; ca approval/RED/invalid receipts | Repo local, no individual license declaration | V03, V11, V12 tool behavior verified | **PARTIAL**. continue bare auto và BUILD explicit resume có hành vi khác nhau |
| [businessforge-product-design](../../../.agents/skills/businessforge-product-design/SKILL.md) | SPEC | Use when planning a BusinessForge feature, information architecture, wizard, onboarding, UX research, or acceptance criteria before UI implementation. | Problem/actors → use-case, UI states và AC | Canonical manifest, workflow evidence, wizard design checks | Repo local, pack v1, no individual license declaration | V03/V14 guided, BD-LIB and AC map | **PARTIAL**. business analysis chuyên sâu chưa có eval |
| [businessforge-quality-engineering](../../../.agents/skills/businessforge-quality-engineering/SKILL.md) | SPEC/BUILD theo scope | Use when writing or reviewing acceptance tests, scoped lint, Release checks, API/UI/Playwright evidence, architecture tests, defensive security review or clean-room verification. | AC/risk/candidate → method, scoped command và evidence | xUnit/Node/Playwright, independent oracle; example stale revision | Repo local, pack v1, no individual license declaration | V05–V15, wrong-scope receipt và setup miss | **PARTIAL**. quality policy chưa chặn TDD/review thiếu |
| [businessforge-senior-dotnet](../../../.agents/skills/businessforge-senior-dotnet/SKILL.md) | SPEC/BUILD theo scope | Use when planning, implementing, or reviewing BusinessForge C#, ASP.NET Core, EF Core/PostgreSQL, ModelGen, Engine, worker, or backend tests. | .NET scope → design/code review và focused proof | Pipeline/Fullstack/.NET; HTTP referral dotnet-webapi | Repo local, no individual license declaration | V06 compile/check, activation NotRun | **IMPLEMENTED_NOT_VERIFIED**. Legacy overlap .NET/Data/CodeGen |
| [businessforge-senior-react](../../../.agents/skills/businessforge-senior-react/SKILL.md) | SPEC/BUILD theo scope | Use when planning, implementing, or reviewing BusinessForge Studio or generated React/TypeScript UI, components, hooks, client state, rendering, or frontend tests. | React scope → UI integration/output proof | Pipeline/Fullstack/UI, compatible Vite/React patterns | Repo local, no individual license declaration | V07/V10 tool use, activation NotRun | **IMPLEMENTED_NOT_VERIFIED**. Legacy overlap UI Engineering |
| [businessforge-spec](../../../.agents/skills/businessforge-spec/SKILL.md) | SPEC | Run BusinessForge SPEC mode to turn a requirement into a versioned business, architecture, UX/UI, interface, and acceptance specification. Use this for specification work only, never to implement. | User intent/source → versioned draft và exact handoff | Triage, repo templates, owning skills, docs-links; two options when material | Repo local, untracked snapshot, no individual license declaration | V13/V14 draft, integrity và trace | **PARTIAL**. automatic completeness/activation not proved |
| [businessforge-ui-engineering](../../../.agents/skills/businessforge-ui-engineering/SKILL.md) | SPEC/BUILD theo scope | Use when implementing or reviewing Studio React/TypeScript, design tokens, dialogs, forms, tables, canvases, responsive layout, accessibility, or browser behavior. | Screen/tokens/behavior → responsive/accessible state và tests | Studio source, browser, static lint; component source ownership | Repo local, pack v1, no individual license declaration | V07/V08/V10, CT-T02 fails | **PARTIAL**. app-wide or token-specific visual checks remain |
| [businessforge-ux](../../../.agents/skills/businessforge-ux/SKILL.md) | SPEC/BUILD theo scope | Design or review BusinessForge Studio and generated-app UX, onboarding, Flow canvas, components, Light/Dark/System, VI/EN, and accessibility. | UI scope → interaction diagram, token reuse và scoped test | Optional configured UI/UX Pro Max; canonical UI fallback, no install | Repo local, no individual license declaration | V03 guided route only | **IMPLEMENTED_NOT_VERIFIED**. Alias Product/UI, avoid duplicate context |
| [csharp-expert](../../../.agents/skills/csharp-expert/SKILL.md) | SPEC/BUILD theo scope | Use when selected by the BusinessForge router. Reference for general C# decisions only; do not install or invoke other plugins. | C# design question → compatible types/code guidance | Docs ref, use pinned C# and .NET constraints | `9303d2c5`, MIT. [Upstream](https://github.com/dotnet/skills/tree/9303d2c59faa933076fb5f9b9efdb6bd6e72fcc0/plugins/dotnet/skills/csharp-expert) | V04 pins; compile is tool proof only | **IMPLEMENTED_NOT_VERIFIED**. Optional scope helper |
| [dotnet-msbuild-target-authoring](../../../.agents/skills/dotnet-msbuild-target-authoring/SKILL.md) | BUILD | Use when selected by the BusinessForge router. MSBuild is orchestration, not a new business compiler. | Target inputs/dependencies → idempotent orchestration | Docs ref on pinned targets; build and target behavior | `9303d2c5`, MIT. [Upstream](https://github.com/dotnet/skills/tree/9303d2c59faa933076fb5f9b9efdb6bd6e72fcc0/plugins/dotnet-msbuild/skills/target-authoring) | V04 pins; target-specific eval NotRun | **IMPLEMENTED_NOT_VERIFIED**. Optional, no business compiler logic in targets |
| [dotnet-template-validation](../../../.agents/skills/dotnet-template-validation/SKILL.md) | BUILD | Use when selected by the BusinessForge router. Only for real dotnet new template.json; do not replace BusinessForge ModelGen or versioned templates. | Real template.json → verify package/install/new contract | Docs ref on official .NET templates | `9303d2c5`, MIT. [Upstream](https://github.com/dotnet/skills/tree/9303d2c59faa933076fb5f9b9efdb6bd6e72fcc0/plugins/dotnet-template-engine/skills/template-validation) | V04 pins; template-specific eval NotRun | **IMPLEMENTED_NOT_VERIFIED**. Optional, not ModelGen |
| [dotnet-test-filter-syntax](../../../.agents/skills/dotnet-test-filter-syntax/SKILL.md) | BUILD | Use when selected by the BusinessForge router. Verify runner and nonzero test selection; do not change test runner. | Test project + runner → filter and nonzero tests | Docs ref; VSTest/xUnit selection | `9303d2c5`, MIT. [Upstream](https://github.com/dotnet/skills/tree/9303d2c59faa933076fb5f9b9efdb6bd6e72fcc0/plugins/dotnet-test/skills/filter-syntax) | V05/V06/V09 verify selected counts | **IMPLEMENTED_NOT_VERIFIED**. Runtime automatic skill selection NotRun |
| [dotnet-webapi](../../../.agents/skills/dotnet-webapi/SKILL.md) | SPEC/BUILD theo scope | Use when adding, changing, or reviewing BusinessForge ASP.NET Core HTTP endpoints, OpenAPI metadata, status codes, or ProblemDetails. | HTTP endpoint contract → auth, OpenAPI and ProblemDetails | Pinned ASP.NET Core ref, app’s typed errors | `be664fd4`, MIT. [Upstream](https://github.com/dotnet/skills/tree/be664fd4c036057473bf46a31023b243a45e00d4/plugins/dotnet-aspnetcore/skills/dotnet-webapi) | V09 Flow endpoint tests, activation NotRun | **IMPLEMENTED_NOT_VERIFIED**. Optional HTTP-specific |
| [frontend-design](../../../.agents/skills/frontend-design/SKILL.md) | SPEC | Reference for frontend-design when selected by the BusinessForge engineering skill router. | Visual brief/tokens → design direction | Pinned docs, BusinessForge palettes/interaction contracts first | `c82f95bc`, Apache-2.0. [Upstream](https://github.com/anthropics/skills/tree/c82f95bc9d46711013adb11f692bcd915f559ce0/skills/frontend-design) | V04 pins; design eval NotRun | **IMPLEMENTED_NOT_VERIFIED**. No override of Product/UI contract |
| [optimizing-ef-core-queries](../../../.agents/skills/optimizing-ef-core-queries/SKILL.md) | SPEC/BUILD theo scope | Use when selected by the BusinessForge router. Use scoped query and read-only diagnostics; never run on production by default. | Specific EF query/plan → scoped optimization | Pinned docs, read-only first; query regression on actual DB | `9303d2c5`, MIT. [Upstream](https://github.com/dotnet/skills/tree/9303d2c59faa933076fb5f9b9efdb6bd6e72fcc0/plugins/dotnet-data/skills/optimizing-ef-core-queries) | V03 prompt choice assessed, DB NotRun | **IMPLEMENTED_NOT_VERIFIED**. Optional, no optimization proof |
| [supabase-postgres-best-practices](../../../.agents/skills/supabase-postgres-best-practices/SKILL.md) | SPEC/BUILD theo scope | Use when selected by the BusinessForge router. PostgreSQL only; no Supabase service, extension, RLS rollout or migration execution by implication. | PostgreSQL design/query → index, RLS or query guidance | Docs-only PostgreSQL reference, no implicit external service | `c9be0e93`, MIT. [Upstream](https://github.com/supabase/agent-skills/tree/c9be0e931b7930f7d02126d04774d904c381e7d7/skills/supabase-postgres-best-practices) | V04 pins; no PostgreSQL runtime | **IMPLEMENTED_NOT_VERIFIED**. Optional, overlap Data Engineering bounded by router |
| [vercel-composition-patterns](../../../.agents/skills/vercel-composition-patterns/SKILL.md) | SPEC/BUILD theo scope | Reference for vercel-composition-patterns when selected by the BusinessForge engineering skill router. | React component boundary → composable API | Docs-only React 19 reference, no framework switch | `5a37a632`, MIT. [Upstream](https://github.com/vercel-labs/agent-skills/tree/5a37a6329fbad3666c3207392a6a7c0110e92efb/skills/composition-patterns) | V04 pins; component-specific eval NotRun | **IMPLEMENTED_NOT_VERIFIED**. Optional, scope overlaps building-components |
| [vercel-react-best-practices](../../../.agents/skills/vercel-react-best-practices/SKILL.md) | SPEC/BUILD theo scope | Use when investigating rendering, request waterfalls, or bundle size in the BusinessForge React/Vite Studio or generated React apps. | React performance → scoped evidence and suggestion | Docs ref, compatible Vite patterns, no added Next conventions | `5a37a632`, MIT. [Upstream](https://github.com/vercel-labs/agent-skills/tree/5a37a6329fbad3666c3207392a6a7c0110e92efb/skills/react-best-practices) | V04 pins, Vite tool only | **IMPLEMENTED_NOT_VERIFIED**. Optional, live skill eval NotRun |
| [web-design-guidelines](../../../.agents/skills/web-design-guidelines/SKILL.md) | SPEC/BUILD theo scope | Reference for web-design-guidelines when selected by the BusinessForge engineering skill router. | Scoped UI files → a11y/review findings | Bundled reference, no external auto-fixes | `5a37a632`, MIT. [Upstream](https://github.com/vercel-labs/agent-skills/tree/5a37a6329fbad3666c3207392a6a7c0110e92efb/skills/web-design-guidelines) | V04 pins; V10 browser tool only | **IMPLEMENTED_NOT_VERIFIED**. Optional, UI Quality overlap |

## Độ phủ và chồng phạm vi

- **Trùng và precedence.** Không có duplicate exact name trong repo. Product/UI vs legacy UX, .NET/Data vs senior .NET, UI vs senior React, và pipeline vs bf-task/bf-review là overlap chức năng. Các entry legacy `businessforge-pipeline`/ `bf-task` có thể dẫn generic continue tới auto, còn BUILD explicit yêu cầu kiểm run đang claim trước. Corpus giữ ranh giới khi được đưa yêu cầu rõ. Chưa có kiểm regression cho skill activation sai mode. [Router audit](ROUTER-AUDIT.md)
- **Business, DDD và kiến trúc.** Product Design, .NET Architecture, Business IR và 5-layer blueprint đủ hướng dẫn ở slice hẹp. Trace ngoại lệ nghiệp vụ có ví dụ trong fixture. Lifecycle, business process modeling và Arena chưa có eval hoặc case độc lập định kỳ. [SPEC audit](WORKFLOW-01-AUDIT.md)
- **UX/UI, Design System, Accessibility.** Có canonical Product/UI, building-components, web-design reference, semantic tokens và app shell test. `CT-T02` fail trên dark theme nên readiness a11y vẫn PARTIAL. Các nguồn tham chiếu kỹ thuật được giới hạn theo hệ đang dùng. [Verification](VERIFICATION-RESULTS.md)
- **.NET, React, DB, QA, security, DevOps.** Có route canonical và tài liệu cụ thể, không cần thêm skill trùng. DevOps có gates và guide, thiếu entry route/eval chuyên biệt. Defensive Review có checklist và OWASP provenance, chưa chạy `SK-SEC-01` như skill eval. Local generic aliases ít input/output/quality criteria cụ thể hơn canonical entries.
- **Guidance và activation.** V14 kiểm đọc SPEC và BUILD có chỉ định, V03 kiểm agent tìm route có corpus, Antigravity Hydrogen Low có guided smoke ghi trong repo. Tự khám phá từ prompt chưa nêu skill, một fresh session mỗi ca, và Claude slash/activation vẫn NotRun. FG-07 thêm evidence trước việc mở rộng pack. [Kế hoạch eval](../../engineering-guidelines/skill-evaluation.md)

## Inventory nguồn ngoài project

Metadata scan đọc tên, version/license nếu khai báo hoặc nhận diện được, dấu hiệu cấu trúc và nguồn của **461 mục tại 47 nguồn có tệp đọc được**. Nguồn gồm home skills của các client và cache plugin có trong catalog phiên này hoặc cấu hình Codex đọc được. Cache có thể có nhiều version của một plugin. Trạng thái enable/activation khác theo client. Các mục dưới có trạng thái **NOT_APPLICABLE** cho router BusinessForge nếu chưa được router/registry tham chiếu. Kiểm chứng activation, ví dụ thực và quality của các mục này là **NotRun**. Legacy UX trỏ tới UI/UX Pro Max như tham chiếu tùy chọn có sẵn trong hai client. Các nguồn ngoài khác không được xác nhận là dependency của project.

Dấu hiệu là metadata/heading, không phải kết quả đánh giá nội dung. T = description/trigger, I = input/prerequisite, O = output, D = tools/dependencies, E = examples, Q = checklist/verification, X = tests/eval. Dấu — nghĩa là scan chưa tìm thấy trường tương ứng. Nguồn plugin cache ghi version thư mục hoặc front matter. License nút nguồn không suy ra cho file thiếu metadata.

Trùng tên giữa nguồn ngoài repo (12 tên): recommended-tools (adcopywriter, mobileappbuilder, uiuxdesigner, webdesign); code-review (engineering-suite-build, engineering-team); codebase-design (engineering-suite-build, engineering-suite-codebase-design, engineering-suite-debug); tdd (engineering-suite-build, engineering-suite-debug); test-driven-development (engineering-suite-build, engineering-suite-debug, superpowers); performance-optimization (engineering-suite-debug, engineering-team); instructions (gpt-531b2331731060003221cbe1a0d90cbd, gpt-fc332c77a8b3952ca4454680464c7db8); user-flows (mobileappbuilder, uiuxdesigner); aidesigner-guide (uiuxdesigner, webdesign); design-to-code (uiuxdesigner, webdesign); landing-page-design (uiuxdesigner, webdesign); ui-ux-pro-max (Codex home, Antigravity config). Không đưa cache trùng vào router để giải quyết độ phủ.

| Skill | Nguồn và path tương đối | Version | License ghi nhận | Dấu hiệu |
|---|---|---|---|---|
| ui-ux-pro-max | Antigravity config · `ui-ux-pro-max` | — | MIT theo reference trong legacy UX | T |
| ad-brief | adcopywriter · `skills/ad-brief` | 1.0.0 | — | TIO |
| ad-copy-review | adcopywriter · `skills/ad-copy-review` | 1.0.0 | — | TI |
| ad-copywriter | adcopywriter · `skills/ad-copywriter` | 1.0.0 | — | TIO |
| ad-copywriter-help | adcopywriter · `skills/ad-copywriter-help` | 1.0.0 | — | TI |
| ad-localization | adcopywriter · `skills/ad-localization` | 1.0.0 | — | TI |
| ad-policy-compliance | adcopywriter · `skills/ad-policy-compliance` | 1.0.0 | — | TI |
| ad-variations-ab-testing | adcopywriter · `skills/ad-variations-ab-testing` | 1.0.0 | — | TIO |
| amazon-ecommerce-ads | adcopywriter · `skills/amazon-ecommerce-ads` | 1.0.0 | — | TI |
| audience-persona | adcopywriter · `skills/audience-persona` | 1.0.0 | — | TIO |
| b2b-saas-ads | adcopywriter · `skills/b2b-saas-ads` | 1.0.0 | — | TI |
| brand-voice | adcopywriter · `skills/brand-voice` | 1.0.0 | — | TIO |
| competitor-ad-analysis | adcopywriter · `skills/competitor-ad-analysis` | 1.0.0 | — | TI |
| copywriting-frameworks | adcopywriter · `skills/copywriting-frameworks` | 1.0.0 | — | TI |
| cta-writer | adcopywriter · `skills/cta-writer` | 1.0.0 | — | TI |
| email-sms-ads | adcopywriter · `skills/email-sms-ads` | 1.0.0 | — | TI |
| facebook-instagram-ads | adcopywriter · `skills/facebook-instagram-ads` | 1.0.0 | — | TI |
| funnel-retargeting-ads | adcopywriter · `skills/funnel-retargeting-ads` | 1.0.0 | — | TI |
| google-display-pmax-ads | adcopywriter · `skills/google-display-pmax-ads` | 1.0.0 | — | TI |
| google-search-ads | adcopywriter · `skills/google-search-ads` | 1.0.0 | — | TIO |
| headline-hook-writer | adcopywriter · `skills/headline-hook-writer` | 1.0.0 | — | TIO |
| landing-page-copy | adcopywriter · `skills/landing-page-copy` | 1.0.0 | — | TI |
| linkedin-ads | adcopywriter · `skills/linkedin-ads` | 1.0.0 | — | TI |
| local-business-ads | adcopywriter · `skills/local-business-ads` | 1.0.0 | — | TI |
| offer-and-usp | adcopywriter · `skills/offer-and-usp` | 1.0.0 | — | TIO |
| print-outdoor-ads | adcopywriter · `skills/print-outdoor-ads` | 1.0.0 | — | TI |
| promo-launch-ads | adcopywriter · `skills/promo-launch-ads` | 1.0.0 | — | TI |
| radio-podcast-ads | adcopywriter · `skills/radio-podcast-ads` | 1.0.0 | — | TI |
| recommended-tools | adcopywriter · `skills/recommended-tools` | 1.0.0 | — | TID |
| rytr-guide | adcopywriter · `skills/rytr-guide` | 1.0.0 | — | TI |
| slogan-tagline-writer | adcopywriter · `skills/slogan-tagline-writer` | 1.0.0 | — | TI |
| social-ads-more | adcopywriter · `skills/social-ads-more` | 1.0.0 | — | TI |
| tiktok-reels-ads | adcopywriter · `skills/tiktok-reels-ads` | 1.0.0 | — | TI |
| youtube-video-ad-scripts | adcopywriter · `skills/youtube-video-ad-scripts` | 1.0.0 | — | TI |
| ads-manager-account-admin | ads-manager · `skills/ads-manager-account-admin` | 0.1.45 | — | TD |
| ads-manager-actionable-review | ads-manager · `skills/ads-manager-actionable-review` | 0.1.45 | — | TOQ |
| ads-manager-ad-creation | ads-manager · `skills/ads-manager-ad-creation` | 0.1.45 | — | TI |
| ads-manager-business-agent-setup | ads-manager · `skills/ads-manager-business-agent-setup` | 0.1.45 | — | T |
| ads-manager-delivery-recovery | ads-manager · `skills/ads-manager-delivery-recovery` | 0.1.45 | — | T |
| ads-manager-entity-management | ads-manager · `skills/ads-manager-entity-management` | 0.1.45 | — | TDQ |
| ads-manager-feed-setup | ads-manager · `skills/ads-manager-feed-setup` | 0.1.45 | — | TQ |
| ads-manager-help | ads-manager · `skills/ads-manager-help` | 0.1.45 | — | T |
| ads-manager-insights | ads-manager · `skills/ads-manager-insights` | 0.1.45 | — | TDE |
| ads-manager-onboarding | ads-manager · `skills/ads-manager-onboarding` | 0.1.45 | — | T |
| ads-manager-review | ads-manager · `skills/ads-manager-review` | 0.1.45 | — | TOQ |
| ads-manager-setup | ads-manager · `skills/ads-manager-setup` | 0.1.45 | — | TI |
| ads-manager-start-agent | ads-manager · `skills/ads-manager-start-agent` | 0.1.45 | — | T |
| ads-manager-starter-campaign | ads-manager · `skills/ads-manager-starter-campaign` | 0.1.45 | — | T |
| draft-business-agent | ads-manager · `skills/draft-business-agent` | 0.1.45 | — | T |
| archify | Agents home · `archify` | — | MIT | TIO |
| filter-queries | app-6943b73823548191a9f9216c6790c453 · `skills/filter-queries` | 2.0.3 | — | T |
| plan-my-day | app-6943b73823548191a9f9216c6790c453 · `skills/plan-my-day` | 2.0.3 | — | T |
| productivity-review | app-6943b73823548191a9f9216c6790c453 · `skills/productivity-review` | 2.0.3 | — | T |
| build-brand-palette | app-696e890a45388191b24c4a36d2177201 · `skills/build-brand-palette` | 3.0.0 | — | TO |
| compose-ui-theme | app-696e890a45388191b24c4a36d2177201 · `skills/compose-ui-theme` | 3.0.0 | — | T |
| direct-creative-palette | app-696e890a45388191b24c4a36d2177201 · `skills/direct-creative-palette` | 3.0.0 | — | T |
| extract-image-palette | app-696e890a45388191b24c4a36d2177201 · `skills/extract-image-palette` | 3.0.0 | — | T |
| generate-design-tokens | app-696e890a45388191b24c4a36d2177201 · `skills/generate-design-tokens` | 3.0.0 | — | T |
| harmonize-palette | app-696e890a45388191b24c4a36d2177201 · `skills/harmonize-palette` | 3.0.0 | — | T |
| plan-interior-palette | app-696e890a45388191b24c4a36d2177201 · `skills/plan-interior-palette` | 3.0.0 | — | T |
| brand-identity | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/brand-identity` | 2.13.0 | — | T |
| business-contact-research | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/business-contact-research` | 2.13.0 | — | T |
| design | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/design` | 2.13.0 | — | T |
| enrich-lead | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/enrich-lead` | 2.13.0 | — | T |
| fantasy-sports | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/fantasy-sports` | 2.13.0 | — | T |
| find-leads | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/find-leads` | 2.13.0 | — | T |
| firecrawl | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/firecrawl` | 2.13.0 | — | T |
| firecrawl-deep-research | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/firecrawl-deep-research` | 2.13.0 | ISC | TEQ |
| flights-and-hotels | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/flights-and-hotels` | 2.13.0 | — | T |
| get-started | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/get-started` | 2.13.0 | — | TOD |
| job-postings | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/job-postings` | 2.13.0 | — | T |
| local-businesses | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/local-businesses` | 2.13.0 | — | T |
| markets-and-filings | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/markets-and-filings` | 2.13.0 | — | T |
| news-coverage | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/news-coverage` | 2.13.0 | — | T |
| prices-and-plans | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/prices-and-plans` | 2.13.0 | — | T |
| property-listings | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/property-listings` | 2.13.0 | — | T |
| read-docs | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/read-docs` | 2.13.0 | — | T |
| seo-audit | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/seo-audit` | 2.13.0 | — | T |
| video-transcripts | app-6a314a73f8ac819195b0d55e36b9c609 · `skills/video-transcripts` | 2.13.0 | — | T |
| capture-tasks-from-meeting-notes | app-6a83901dde988191b3f3cefdcc19acfa · `skills/capture-tasks-from-meeting-notes` | 2.0.2 | — | TEQ |
| generate-status-report | app-6a83901dde988191b3f3cefdcc19acfa · `skills/generate-status-report` | 2.0.2 | — | TEQ |
| jira-sprint-dashboard | app-6a83901dde988191b3f3cefdcc19acfa · `skills/jira-sprint-dashboard` | 2.0.2 | — | TO |
| search-company-knowledge | app-6a83901dde988191b3f3cefdcc19acfa · `skills/search-company-knowledge` | 2.0.2 | — | TOEQ |
| spec-to-backlog | app-6a83901dde988191b3f3cefdcc19acfa · `skills/spec-to-backlog` | 2.0.2 | — | TIDEQ |
| triage-issue | app-6a83901dde988191b3f3cefdcc19acfa · `skills/triage-issue` | 2.0.2 | — | TE |
| build-3d-game-rooms | build-3d-game-rooms · `skills/build-3d-game-rooms` | 0.3.3 | — | TD |
| frontend-app-builder | build-web-apps · `skills/frontend-app-builder` | 5fd93af4 | — | TQ |
| frontend-testing-debugging | build-web-apps · `skills/frontend-testing-debugging` | 5fd93af4 | — | TQ |
| react-best-practices | build-web-apps · `skills/react-best-practices` | 5fd93af4 | — | T |
| shadcn | build-web-apps · `skills/shadcn-best-practices` | 5fd93af4 | — | TIE |
| stripe-best-practices | build-web-apps · `skills/stripe-best-practices` | 5fd93af4 | — | T |
| supabase-postgres-best-practices | build-web-apps · `skills/supabase-best-practices` | 5fd93af4 | — | T |
| canva-agent-guide | canva · `skills/canva-agent-guide` | 17.0.4 | Apache-2.0 | TDQ |
| canva-autofill | canva · `skills/canva-autofill` | 17.0.4 | — | TE |
| canva-brand-check | canva · `skills/canva-brand-check` | 17.0.4 | — | TIQ |
| canva-bulk-create | canva · `skills/canva-bulk-create` | 17.0.4 | — | T |
| canva-cli | canva · `skills/canva-cli` | 17.0.4 | — | T |
| canva-create-flyer | canva · `skills/canva-create-flyer` | 17.0.4 | Apache-2.0 | TQ |
| canva-design-feedback | canva · `skills/canva-design-feedback` | 17.0.4 | — | T |
| canva-edit-design | canva · `skills/canva-edit-design` | 17.0.4 | — | T |
| canva-implement-feedback | canva · `skills/canva-implement-feedback` | 17.0.4 | — | T |
| canva-instagram-post | canva · `skills/canva-instagram-post` | 17.0.4 | — | TIDQ |
| canva-product-ad | canva · `skills/canva-product-ad` | 17.0.4 | Apache-2.0 | TQ |
| canva-resize-for-social-media | canva · `skills/canva-resize-for-social-media` | 17.0.4 | — | T |
| canva-social-media-campaign | canva · `skills/canva-social-media-campaign` | 17.0.4 | Apache-2.0 | TQ |
| canva-thumbnail-maker | canva · `skills/canva-thumbnail-maker` | 17.0.4 | — | T |
| find-docs | Claude home · `find-docs` | — | — | TO |
| playwright-cli | Claude home · `playwright-cli` | — | — | TODEX |
| agents-sdk | cloudflare · `skills/agents-sdk` | 5fd93af4 | Apache-2.0 | TQ |
| building-ai-agent-on-cloudflare | cloudflare · `skills/building-ai-agent-on-cloudflare` | 5fd93af4 | — | TIX |
| building-mcp-server-on-cloudflare | cloudflare · `skills/building-mcp-server-on-cloudflare` | 5fd93af4 | — | TIDX |
| cloudflare | cloudflare · `skills/cloudflare` | 5fd93af4 | Apache-2.0 | TD |
| durable-objects | cloudflare · `skills/durable-objects` | 5fd93af4 | — | T |
| sandbox-sdk | cloudflare · `skills/sandbox-sdk` | 5fd93af4 | — | TQ |
| web-perf | cloudflare · `skills/web-perf` | 5fd93af4 | — | TODQ |
| workers-best-practices | cloudflare · `skills/workers-best-practices` | 5fd93af4 | — | T |
| wrangler | cloudflare · `skills/wrangler` | 5fd93af4 | Apache-2.0 | TOQX |
| android-native-dev | Codex home · `android-native-dev` | — | MIT | TIDQX |
| buddy-sings | Codex home · `buddy-sings` | — | MIT | TI |
| create-statusline | Codex home · `.system/create-statusline` | — | — | TQ |
| elasticsearch-docs | Codex home · `elasticsearch-docs` | — | — | T |
| flutter-dev | Codex home · `flutter-dev` | — | MIT | TQ |
| frontend-dev | Codex home · `frontend-dev` | — | MIT | TODQ |
| fullstack-dev | Codex home · `fullstack-dev` | — | MIT | TIDQX |
| gif-sticker-maker | Codex home · `gif-sticker-maker` | — | MIT | TI |
| imagegen | Codex home · `.system/imagegen` | — | Apache-2.0 | TODE |
| ios-application-dev | Codex home · `ios-application-dev` | — | MIT | TQ |
| minimax-docx | Codex home · `minimax-docx` | — | MIT | TQ |
| minimax-music-gen | Codex home · `minimax-music-gen` | — | MIT | TID |
| minimax-music-playlist | Codex home · `minimax-music-playlist` | — | MIT | TIE |
| minimax-pdf | Codex home · `minimax-pdf` | — | MIT | T |
| minimax-xlsx | Codex home · `minimax-xlsx` | — | MIT | TD |
| mmx-cli | Codex home · `minimax-multimodal-toolkit` | — | — | TID |
| openai-docs | Codex home · `.system/openai-docs` | — | Apache-2.0 | T |
| pptx-generator | Codex home · `pptx-generator` | — | MIT | TIOD |
| projects-architecture | Codex home · `projects-architecture` | — | — | T |
| projects-dart | Codex home · `projects-dart` | — | — | T |
| projects-docker | Codex home · `projects-docker` | — | — | T |
| projects-dotnet | Codex home · `projects-dotnet` | — | — | T |
| projects-flutter | Codex home · `projects-flutter` | — | — | T |
| projects-multi-agents | Codex home · `projects-multi-agents` | — | — | T |
| projects-opensearch-index | Codex home · `projects-opensearch-index` | — | — | T |
| projects-opensearch-query | Codex home · `projects-opensearch-query` | — | — | T |
| projects-opensearch-security | Codex home · `projects-opensearch-security` | — | — | T |
| projects-opensearch-vector | Codex home · `projects-opensearch-vector` | — | — | T |
| projects-python | Codex home · `projects-python` | — | — | T |
| projects-react | Codex home · `projects-react` | — | — | T |
| projects-react-native | Codex home · `projects-react-native` | — | — | T |
| projects-testing | Codex home · `projects-testing` | — | — | T |
| projects-ui-designer | Codex home · `projects-ui-designer` | — | — | TQ |
| react-native-dev | Codex home · `react-native-dev` | — | MIT | TQ |
| review-agent | Codex home · `.system/review-agent` | — | — | TO |
| shader-dev | Codex home · `shader-dev` | — | MIT | TO |
| skill-creator | Codex home · `.system/skill-creator` | — | Apache-2.0 | T |
| skill-installer | Codex home · `.system/skill-installer` | — | Apache-2.0 | T |
| telegram | Codex home · `telegram` | — | — | T |
| ui-ux-pro-max | Codex home · `ui-ux-pro-max` | — | MIT | TIODE |
| vision-analysis | Codex home · `vision-analysis` | — | MIT | TIODE |
| desktop-review | codex-app-tools · `skills/desktop-review` | 26.1204.51411 | — | T |
| documents | documents · `skills/documents` | 26.1209.12334 | LICENSE | TD |
| api-and-interface-design | engineering-suite-build · `skills/api-and-interface-design` | 2.0.0 | — | TIOQ |
| code-review | engineering-suite-build · `skills/code-review` | 2.0.0 | — | T |
| codebase-design | engineering-suite-build · `skills/codebase-design` | 2.0.0 | — | T |
| entry-build | engineering-suite-build · `skills/entry-build` | 2.0.0 | — | T |
| git-workflow-and-versioning | engineering-suite-build · `skills/git-workflow-and-versioning` | 2.0.0 | — | TQX |
| implement | engineering-suite-build · `skills/implement` | 2.0.0 | — | T |
| implement-spec | engineering-suite-build · `skills/implement-spec` | 2.0.0 | — | T |
| incremental-implementation | engineering-suite-build · `skills/incremental-implementation` | 2.0.0 | — | TQ |
| source-driven-development | engineering-suite-build · `skills/source-driven-development` | 2.0.0 | — | TQ |
| tdd | engineering-suite-build · `skills/tdd` | 2.0.0 | — | TX |
| test-driven-development | engineering-suite-build · `skills/test-driven-development` | 2.0.0 | — | TQX |
| codebase-design | engineering-suite-codebase-design · `skills/codebase-design` | 2.0.0 | — | T |
| entry-codebase-design | engineering-suite-codebase-design · `skills/entry-codebase-design` | 2.0.0 | — | T |
| improve-codebase-architecture | engineering-suite-codebase-design · `skills/improve-codebase-architecture` | 2.0.0 | — | T |
| setup-ts-deep-modules | engineering-suite-codebase-design · `skills/setup-ts-deep-modules` | 2.0.0 | — | TE |
| browser-testing-with-devtools | engineering-suite-debug · `skills/browser-testing-with-devtools` | 2.0.0 | — | TDQX |
| codebase-design | engineering-suite-debug · `skills/codebase-design` | 2.0.0 | — | T |
| debugging-and-error-recovery | engineering-suite-debug · `skills/debugging-and-error-recovery` | 2.0.0 | — | TOQX |
| diagnosing-bugs | engineering-suite-debug · `skills/diagnosing-bugs` | 2.0.0 | — | TX |
| entry-debug | engineering-suite-debug · `skills/entry-debug` | 2.0.0 | — | T |
| performance-optimization | engineering-suite-debug · `skills/performance-optimization` | 2.0.0 | — | TQ |
| resolving-merge-conflicts | engineering-suite-debug · `skills/resolving-merge-conflicts` | 2.0.0 | — | T |
| tdd | engineering-suite-debug · `skills/tdd` | 2.0.0 | — | TX |
| test-driven-development | engineering-suite-debug · `skills/test-driven-development` | 2.0.0 | — | TQX |
| backend-development | engineering-team · `skills/backend-development` | 1.0.1 | — | T |
| business-analysis | engineering-team · `skills/business-analysis` | 1.0.1 | — | T |
| code-review | engineering-team · `skills/code-review` | 1.0.1 | — | T |
| database-api-design | engineering-team · `skills/database-api-design` | 1.0.1 | — | T |
| debugging-recovery | engineering-team · `skills/debugging-recovery` | 1.0.1 | — | T |
| devops-delivery | engineering-team · `skills/devops-delivery` | 1.0.1 | — | T |
| documentation-handoff | engineering-team · `skills/documentation-handoff` | 1.0.1 | — | T |
| dotnet-development | engineering-team · `skills/dotnet-development` | 1.0.1 | — | T |
| engineering-orchestrator | engineering-team · `skills/engineering-orchestrator` | 1.0.1 | — | TO |
| frontend-development | engineering-team · `skills/frontend-development` | 1.0.1 | — | T |
| implementation-planning | engineering-team · `skills/implementation-planning` | 1.0.1 | — | T |
| integration-ai-mcp | engineering-team · `skills/integration-ai-mcp` | 1.0.1 | — | T |
| llm-rag-engineering | engineering-team · `skills/llm-rag-engineering` | 1.0.1 | — | T |
| mcp-server-development | engineering-team · `skills/mcp-server-development` | 1.0.1 | — | T |
| mobile-development | engineering-team · `skills/mobile-development` | 1.0.1 | — | T |
| performance-optimization | engineering-team · `skills/performance-optimization` | 1.0.1 | — | T |
| playwright-e2e | engineering-team · `skills/playwright-e2e` | 1.0.1 | — | T |
| product-discovery | engineering-team · `skills/product-discovery` | 1.0.1 | — | T |
| python-development | engineering-team · `skills/python-development` | 1.0.1 | — | T |
| qa-testing | engineering-team · `skills/qa-testing` | 1.0.1 | — | T |
| react-typescript-development | engineering-team · `skills/react-typescript-development` | 1.0.1 | — | T |
| repository-analysis | engineering-team · `skills/repository-analysis` | 1.0.1 | — | T |
| requirements-specification | engineering-team · `skills/requirements-specification` | 1.0.1 | — | TI |
| rust-development | engineering-team · `skills/rust-development` | 1.0.1 | — | T |
| security-review | engineering-team · `skills/security-review` | 1.0.1 | — | T |
| solution-architecture | engineering-team · `skills/solution-architecture` | 1.0.1 | — | T |
| sql-postgresql-development | engineering-team · `skills/sql-postgresql-development` | 1.0.1 | — | T |
| tdd-implementation | engineering-team · `skills/tdd-implementation` | 1.0.1 | — | TX |
| technology-selection | engineering-team · `skills/technology-selection` | 1.0.1 | — | T |
| ux-ui-design | engineering-team · `skills/ux-ui-design` | 1.0.1 | — | T |
| verification | engineering-team · `skills/verification` | 1.0.1 | — | TQ |
| figma-3d-transforms | figma · `skills/figma-3d-transforms` | 26.0.0 | — | T |
| figma-add-prototyping | figma · `skills/figma-add-prototyping` | 26.0.0 | — | TO |
| figma-code-connect | figma · `skills/figma-code-connect` | 26.0.0 | — | TIE |
| figma-code-connect | figma · `skills/figma-code-connect` | 5fd93af4 | — | TIE |
| figma-code-workflows | figma · `skills/figma-code-workflows` | 26.0.0 | — | TO |
| figma-create-new-file | figma · `skills/figma-create-new-file` | 26.0.0 | — | T |
| figma-create-new-file | figma · `skills/figma-create-new-file` | 5fd93af4 | — | TO |
| figma-design-to-code | figma · `skills/figma-design-to-code` | 26.0.0 | — | TQ |
| figma-design-to-code | figma · `skills/figma-design-to-code` | 5fd93af4 | — | TO |
| figma-generate-design | figma · `skills/figma-generate-design` | 26.0.0 | — | TIO |
| figma-generate-design | figma · `skills/figma-generate-design` | 5fd93af4 | — | TIO |
| figma-generate-diagram | figma · `skills/figma-generate-diagram` | 26.0.0 | — | TD |
| figma-generate-diagram | figma · `skills/figma-generate-diagram` | 5fd93af4 | — | TD |
| figma-generate-library | figma · `skills/figma-generate-library` | 26.0.0 | — | T |
| figma-generate-library | figma · `skills/figma-generate-library` | 5fd93af4 | — | T |
| figma-generative-plugins | figma · `skills/figma-generative-plugins` | 26.0.0 | — | T |
| figma-implement-motion | figma · `skills/figma-implement-motion` | 26.0.0 | — | TIDE |
| figma-implement-motion | figma · `skills/figma-implement-motion` | 5fd93af4 | — | TIDE |
| figma-shaders | figma · `skills/figma-shaders` | 26.0.0 | — | T |
| figma-spec | figma · `skills/figma-spec` | 26.0.0 | — | T |
| figma-swiftui | figma · `skills/figma-swiftui` | 26.0.0 | — | T |
| figma-swiftui | figma · `skills/figma-swiftui` | 5fd93af4 | — | T |
| figma-use | figma · `skills/figma-use` | 26.0.0 | — | TOEQ |
| figma-use | figma · `skills/figma-use` | 5fd93af4 | — | TOEQ |
| figma-use-figjam | figma · `skills/figma-use-figjam` | 26.0.0 | — | TD |
| figma-use-figjam | figma · `skills/figma-use-figjam` | 5fd93af4 | — | TD |
| figma-use-motion | figma · `skills/figma-use-motion` | 26.0.0 | — | TQ |
| figma-use-motion | figma · `skills/figma-use-motion` | 5fd93af4 | — | TQ |
| figma-use-slides | figma · `skills/figma-use-slides` | 26.0.0 | — | T |
| figma-use-slides | figma · `skills/figma-use-slides` | 5fd93af4 | — | T |
| figma-weave-workflows | figma · `skills/figma-weave-workflows` | 26.0.0 | — | T |
| about-page | frontend-design-premium · `skills/about-page` | 2.0.5 | — | TOQ |
| blog-posts | frontend-design-premium · `skills/blog-posts` | 2.0.5 | — | TOQ |
| blog-strategy | frontend-design-premium · `skills/blog-strategy` | 2.0.5 | — | TOQ |
| booking-setup | frontend-design-premium · `skills/booking-setup` | 2.0.5 | — | TODQ |
| brand-kit | frontend-design-premium · `skills/brand-kit` | 2.0.5 | — | TOQ |
| builder-guide | frontend-design-premium · `skills/builder-guide` | 2.0.5 | — | TOQ |
| contact-page | frontend-design-premium · `skills/contact-page` | 2.0.5 | — | TOQ |
| conversion-rewrite | frontend-design-premium · `skills/conversion-rewrite` | 2.0.5 | — | TOQX |
| domain-names | frontend-design-premium · `skills/domain-names` | 2.0.5 | — | TOQ |
| faq-page | frontend-design-premium · `skills/faq-page` | 2.0.5 | — | TOQ |
| framework-export | frontend-design-premium · `skills/framework-export` | 2.0.5 | — | TOQ |
| full-site-generator | frontend-design-premium · `skills/full-site-generator` | 2.0.5 | — | TOQ |
| homepage-copy | frontend-design-premium · `skills/homepage-copy` | 2.0.5 | — | TOQ |
| html-website | frontend-design-premium · `skills/html-website` | 2.0.5 | — | TOQ |
| industry-starters | frontend-design-premium · `skills/industry-starters` | 2.0.5 | — | TOQ |
| landing-page | frontend-design-premium · `skills/landing-page` | 2.0.5 | — | TOQ |
| launch-checklist | frontend-design-premium · `skills/launch-checklist` | 2.0.5 | — | TOQ |
| lead-forms | frontend-design-premium · `skills/lead-forms` | 2.0.5 | — | TOQ |
| legal-pages | frontend-design-premium · `skills/legal-pages` | 2.0.5 | — | TOQ |
| local-seo | frontend-design-premium · `skills/local-seo` | 2.0.5 | — | TOQ |
| membership-site | frontend-design-premium · `skills/membership-site` | 2.0.5 | — | TOQ |
| online-store | frontend-design-premium · `skills/online-store` | 2.0.5 | — | TOQ |
| portfolio-page | frontend-design-premium · `skills/portfolio-page` | 2.0.5 | — | TOQ |
| pricing-page | frontend-design-premium · `skills/pricing-page` | 2.0.5 | — | TOQ |
| services-page | frontend-design-premium · `skills/services-page` | 2.0.5 | — | TOQ |
| site-editor | frontend-design-premium · `skills/site-editor` | 2.0.5 | — | TOQ |
| website-audit | frontend-design-premium · `skills/website-audit` | 2.0.5 | — | TOQ |
| website-builder | frontend-design-premium · `skills/website-builder` | 2.0.5 | — | TOQ |
| website-images | frontend-design-premium · `skills/website-images` | 2.0.5 | — | TOQ |
| website-plan | frontend-design-premium · `skills/website-plan` | 2.0.5 | — | TOQ |
| website-seo | frontend-design-premium · `skills/website-seo` | 2.0.5 | — | TOQ |
| website-tools | frontend-design-premium · `skills/website-tools` | 2.0.5 | — | TODQ |
| website-translation | frontend-design-premium · `skills/website-translation` | 2.0.5 | — | TOQ |
| accidental-data-loss-prevention | Gemini home · `accidental-data-loss-prevention` | — | Apache-2.0 | T |
| bigquery-data-transfer-service | Gemini home · `bigquery-data-transfer-service` | — | Apache-2.0 | TQ |
| building-data-apps | Gemini home · `building-data-apps` | — | Apache-2.0 | T |
| cloud-databases-onboarding | Gemini home · `cloud-databases-onboarding` | — | Apache-2.0 | TI |
| data-autocleaning | Gemini home · `data-autocleaning` | — | Apache-2.0 | TIQ |
| dataform-bigquery | Gemini home · `dataform-bigquery` | — | Apache-2.0 | TQ |
| dbt-bigquery | Gemini home · `dbt-bigquery` | — | Apache-2.0 | TQ |
| discover-assets | Gemini home · `discover-assets` | — | Apache-2.0 | TDE |
| enforcing-resource-attribution | Gemini home · `enforcing-resource-attribution` | — | Apache-2.0 | TE |
| gcp-data-pipelines | Gemini home · `gcp-data-pipelines` | — | Apache-2.0 | TD |
| gcp-dataflow | Gemini home · `gcp-dataflow` | — | Apache-2.0 | TI |
| gcp-pipeline-orchestration | Gemini home · `gcp-pipeline-orchestration` | — | Apache-2.0 | T |
| gcp-pipeline-resource-provisioning | Gemini home · `gcp-pipeline-resource-provisioning` | — | Apache-2.0 | T |
| gcp-spark | Gemini home · `gcp-spark` | — | Apache-2.0 | TIQ |
| gcp-spark-observability | Gemini home · `gcp-spark-observability` | — | Apache-2.0 | T |
| gcp-spark-troubleshooting | Gemini home · `gcp-spark-troubleshooting` | — | Apache-2.0 | TI |
| managing-python-dependencies | Gemini home · `managing-python-dependencies` | — | Apache-2.0 | TD |
| ml-best-practices | Gemini home · `ml-best-practices` | — | Apache-2.0 | T |
| notebook-guidance | Gemini home · `notebook-guidance` | — | Apache-2.0 | T |
| schema-mapping | Gemini home · `schema-mapping` | — | Apache-2.0 | TIOE |
| skill-repair | Gemini home · `skill-repair` | — | Apache-2.0 | TE |
| google-docs | google-drive · `skills/google-docs` | 0.1.28 | — | TO |
| google-drive | google-drive · `skills/google-drive` | 0.1.28 | — | T |
| google-drive-comments | google-drive · `skills/google-drive-comments` | 0.1.28 | — | T |
| google-sheets | google-drive · `skills/google-sheets` | 0.1.28 | — | TIQ |
| google-slides | google-drive · `skills/google-slides` | 0.1.28 | — | TO |
| instructions | gpt-531b2331731060003221cbe1a0d90cbd · `skills/instructions` | 1.0.1 | — | T |
| instructions | gpt-fc332c77a8b3952ca4454680464c7db8 · `skills/instructions` | 1.0.0 | — | TO |
| audit-hosting | hostinger-connector · `skills/audit-hosting` | 0.2.0 | — | T |
| connect-domain | hostinger-connector · `skills/connect-domain` | 0.2.0 | — | TQ |
| deploy-to-hosting | hostinger-connector · `skills/deploy-to-hosting` | 0.2.0 | — | TQ |
| hostinger | hostinger-connector · `skills/hostinger` | 0.2.0 | — | T |
| hostinger-headless | hostinger-connector · `skills/hostinger-headless` | 0.2.0 | — | T |
| maintain-wordpress | hostinger-connector · `skills/maintain-wordpress` | 0.2.0 | — | TE |
| migrate-to-hosting | hostinger-connector · `skills/migrate-to-hosting` | 0.2.0 | — | TX |
| troubleshoot-website | hostinger-connector · `skills/troubleshoot-website` | 0.2.0 | — | T |
| adalo-guide | mobileappbuilder · `skills/adalo-guide` | 1.0.1 | — | T |
| ai-features | mobileappbuilder · `skills/ai-features` | 1.0.1 | — | TO |
| analytics-maintenance | mobileappbuilder · `skills/analytics-maintenance` | 1.0.1 | — | TO |
| app-builder-help | mobileappbuilder · `skills/app-builder-help` | 1.0.1 | — | T |
| app-cost-timeline | mobileappbuilder · `skills/app-cost-timeline` | 1.0.1 | — | TO |
| app-icon-branding | mobileappbuilder · `skills/app-icon-branding` | 1.0.1 | — | TO |
| app-idea-validator | mobileappbuilder · `skills/app-idea-validator` | 1.0.1 | — | TO |
| app-logic-actions | mobileappbuilder · `skills/app-logic-actions` | 1.0.1 | — | TO |
| app-onboarding | mobileappbuilder · `skills/app-onboarding` | 1.0.1 | — | TO |
| app-spec-prd | mobileappbuilder · `skills/app-spec-prd` | 1.0.1 | — | TO |
| app-store-optimization | mobileappbuilder · `skills/app-store-optimization` | 1.0.1 | — | TO |
| app-store-publishing | mobileappbuilder · `skills/app-store-publishing` | 1.0.1 | — | TO |
| booking-app | mobileappbuilder · `skills/booking-app` | 1.0.1 | — | TO |
| business-internal-app | mobileappbuilder · `skills/business-internal-app` | 1.0.1 | — | TO |
| code-generator | mobileappbuilder · `skills/code-generator` | 1.0.1 | — | TO |
| database-designer | mobileappbuilder · `skills/database-designer` | 1.0.1 | — | TO |
| directory-events-course-app | mobileappbuilder · `skills/directory-events-course-app` | 1.0.1 | — | TO |
| integrations-apis | mobileappbuilder · `skills/integrations-apis` | 1.0.1 | — | TO |
| launch-marketing-copy | mobileappbuilder · `skills/launch-marketing-copy` | 1.0.1 | — | TO |
| marketplace-app | mobileappbuilder · `skills/marketplace-app` | 1.0.1 | — | TO |
| mobile-app-builder | mobileappbuilder · `skills/mobile-app-builder` | 1.0.1 | — | T |
| monetization-payments | mobileappbuilder · `skills/monetization-payments` | 1.0.1 | — | TO |
| no-code-build-guide | mobileappbuilder · `skills/no-code-build-guide` | 1.0.1 | — | TO |
| privacy-legal-pages | mobileappbuilder · `skills/privacy-legal-pages` | 1.0.1 | — | TO |
| push-notifications | mobileappbuilder · `skills/push-notifications` | 1.0.1 | — | TO |
| recommended-tools | mobileappbuilder · `skills/recommended-tools` | 1.0.1 | — | TD |
| screen-designer | mobileappbuilder · `skills/screen-designer` | 1.0.1 | — | TO |
| social-community-app | mobileappbuilder · `skills/social-community-app` | 1.0.1 | — | TO |
| store-food-ordering-app | mobileappbuilder · `skills/store-food-ordering-app` | 1.0.1 | — | TO |
| testing-debugging | mobileappbuilder · `skills/testing-debugging` | 1.0.1 | — | TO |
| ui-design-system | mobileappbuilder · `skills/ui-design-system` | 1.0.1 | — | TOQ |
| user-accounts-auth | mobileappbuilder · `skills/user-accounts-auth` | 1.0.1 | — | TO |
| user-flows | mobileappbuilder · `skills/user-flows` | 1.0.1 | — | TO |
| chrome-extensions | modern-web-guidance · `skills/chrome-extensions` | 1.0.0 | — | TOQ |
| modern-web-guidance | modern-web-guidance · `skills/modern-web-guidance` | 1.0.0 | — | TQ |
| maintain-space | pages · `skills/maintain-space` | 0.1.26 | — | TE |
| manage-schedules | pages · `skills/manage-schedules` | 0.1.26 | — | T |
| organize-space | pages · `skills/organize-space` | 0.1.26 | — | TE |
| write-page | pages · `skills/write-page` | 0.1.26 | — | TQ |
| pdf | pdf · `skills/pdf` | 26.1209.12334 | — | TODQ |
| plan | plan · `skills/plan` | 0.43.0 | — | TI |
| create-plugin | plugin-creator · `skills/create-plugin` | 0.1.28 | — | T |
| prepare-plugin-submission | plugin-creator · `skills/prepare-plugin-submission` | 0.1.28 | — | T |
| update-plugin | plugin-creator · `skills/update-plugin` | 0.1.28 | — | TQ |
| plugin-management | plugin-management · `skills/plugin-management` | 0.1.0 | — | T |
| Presentations | presentations · `skills/presentations` | 26.1209.12334 | — | TIOD |
| record-and-replay | record-and-replay · `skills/record-and-replay` | 1.0.1002225 | — | T |
| sites | sites · `skills/sites` | 1.1.7 | — | T |
| sites-remix | sites · `skills/sites-remix` | 1.1.7 | — | TI |
| excel-live-control | spreadsheets · `skills/excel-live-control` | 26.1209.12334 | — | TIDEQ |
| Spreadsheets | spreadsheets · `skills/spreadsheets` | 26.1209.12334 | — | TIDEQ |
| brainstorming | superpowers · `skills/brainstorming` | 7.0.1 | — | T |
| diagnosing-superpowers | superpowers · `skills/diagnosing-superpowers` | 7.0.1 | — | T |
| dispatching-parallel-agents | superpowers · `skills/dispatching-parallel-agents` | 7.0.1 | — | TEQ |
| executing-plans | superpowers · `skills/executing-plans` | 7.0.1 | — | T |
| finishing-a-development-branch | superpowers · `skills/finishing-a-development-branch` | 7.0.1 | — | TOQX |
| receiving-code-review | superpowers · `skills/receiving-code-review` | 7.0.1 | — | TE |
| requesting-code-review | superpowers · `skills/requesting-code-review` | 7.0.1 | — | TE |
| subagent-driven-development | superpowers · `skills/subagent-driven-development` | 7.0.1 | — | T |
| systematic-debugging | superpowers · `skills/systematic-debugging` | 7.0.1 | — | T |
| test-driven-development | superpowers · `skills/test-driven-development` | 7.0.1 | — | TEQX |
| using-git-worktrees | superpowers · `skills/using-git-worktrees` | 7.0.1 | — | TDQ |
| using-superpowers | superpowers · `skills/using-superpowers` | 7.0.1 | — | T |
| verification-before-completion | superpowers · `skills/verification-before-completion` | 7.0.1 | — | TQ |
| writing-plans | superpowers · `skills/writing-plans` | 7.0.1 | — | T |
| writing-skills | superpowers · `skills/writing-skills` | 7.0.1 | — | TIDEQX |
| template-creator | template-creator · `skills/template-creator` | 26.1209.12334 | — | T |
| tunnel-mcp | tunnel-mcp · `skills/tunnel-mcp` | local | — | T |
| accessibility-audit | uiuxdesigner · `skills/accessibility-audit` | 1.1.0 | — | TIOQ |
| aidesigner-guide | uiuxdesigner · `skills/aidesigner-guide` | 1.1.0 | — | TI |
| color-typography-theming | uiuxdesigner · `skills/color-typography-theming` | 1.1.0 | — | TIOQ |
| component-design | uiuxdesigner · `skills/component-design` | 1.1.0 | — | TIOQ |
| conversion-optimization | uiuxdesigner · `skills/conversion-optimization` | 1.1.0 | — | TIOQ |
| dashboard-saas-ui | uiuxdesigner · `skills/dashboard-saas-ui` | 1.1.0 | — | TIOQ |
| design-handoff | uiuxdesigner · `skills/design-handoff` | 1.1.0 | — | TIOQ |
| design-inspiration-trends | uiuxdesigner · `skills/design-inspiration-trends` | 1.1.0 | — | TIOQ |
| design-system-builder | uiuxdesigner · `skills/design-system-builder` | 1.1.0 | — | TIOQ |
| design-to-code | uiuxdesigner · `skills/design-to-code` | 1.1.0 | — | TIOQ |
| ecommerce-ux | uiuxdesigner · `skills/ecommerce-ux` | 1.1.0 | — | TIOQ |
| figma-workflow | uiuxdesigner · `skills/figma-workflow` | 1.1.0 | — | TIOQ |
| forms-onboarding-ux | uiuxdesigner · `skills/forms-onboarding-ux` | 1.1.0 | — | TIOQ |
| high-fidelity-mockups | uiuxdesigner · `skills/high-fidelity-mockups` | 1.1.0 | — | TIOQ |
| information-architecture | uiuxdesigner · `skills/information-architecture` | 1.1.0 | — | TIOQ |
| landing-page-design | uiuxdesigner · `skills/landing-page-design` | 1.1.0 | — | TIOQ |
| layout-grid-hierarchy | uiuxdesigner · `skills/layout-grid-hierarchy` | 1.1.0 | — | TIOQ |
| microinteractions-motion | uiuxdesigner · `skills/microinteractions-motion` | 1.1.0 | — | TIOQ |
| mobile-app-ui | uiuxdesigner · `skills/mobile-app-ui` | 1.1.0 | — | TIOQ |
| personas-journey-maps | uiuxdesigner · `skills/personas-journey-maps` | 1.1.0 | — | TIOQ |
| prototyping | uiuxdesigner · `skills/prototyping` | 1.1.0 | — | TIOQ |
| recommended-tools | uiuxdesigner · `skills/recommended-tools` | 1.1.0 | — | TID |
| redesign-makeover | uiuxdesigner · `skills/redesign-makeover` | 1.1.0 | — | TIOQ |
| ui-ux-designer | uiuxdesigner · `skills/ui-ux-designer` | 1.1.0 | — | TIQ |
| ui-ux-help | uiuxdesigner · `skills/ui-ux-help` | 1.1.0 | — | TI |
| usability-testing | uiuxdesigner · `skills/usability-testing` | 1.1.0 | — | TIOQ |
| user-flows | uiuxdesigner · `skills/user-flows` | 1.1.0 | — | TIOQ |
| ux-audit-critique | uiuxdesigner · `skills/ux-audit-critique` | 1.1.0 | — | TIOQ |
| ux-career-interview | uiuxdesigner · `skills/ux-career-interview` | 1.1.0 | — | TIOQ |
| ux-portfolio-case-study | uiuxdesigner · `skills/ux-portfolio-case-study` | 1.1.0 | — | TIOQ |
| ux-research-plan | uiuxdesigner · `skills/ux-research-plan` | 1.1.0 | — | TIOQ |
| ux-writing-microcopy | uiuxdesigner · `skills/ux-writing-microcopy` | 1.1.0 | — | TIOQ |
| website-ui-design | uiuxdesigner · `skills/website-ui-design` | 1.1.0 | — | TIOQ |
| wireframes | uiuxdesigner · `skills/wireframes` | 1.1.0 | — | TIOQ |
| visualize | visualize · `skills/visualize` | 1.0.131 | — | TO |
| webcmd-browser | webcmd · `skills/webcmd-browser` | 0.8.4 | — | TI |
| aidesigner-guide | webdesign · `skills/aidesigner-guide` | 1.0.1 | — | TI |
| blog-design | webdesign · `skills/blog-design` | 1.0.1 | — | TI |
| brand-for-web | webdesign · `skills/brand-for-web` | 1.0.1 | — | TI |
| color-palette | webdesign · `skills/color-palette` | 1.0.1 | — | TI |
| conversion-design | webdesign · `skills/conversion-design` | 1.0.1 | — | TI |
| dark-mode-theming | webdesign · `skills/dark-mode-theming` | 1.0.1 | — | TI |
| design-brief | webdesign · `skills/design-brief` | 1.0.1 | — | TIO |
| design-review | webdesign · `skills/design-review` | 1.0.1 | — | TI |
| design-styles-trends | webdesign · `skills/design-styles-trends` | 1.0.1 | — | TI |
| design-system | webdesign · `skills/design-system` | 1.0.1 | — | TI |
| design-to-code | webdesign · `skills/design-to-code` | 1.0.1 | — | TI |
| ecommerce-design | webdesign · `skills/ecommerce-design` | 1.0.1 | — | TI |
| figma-and-handoff | webdesign · `skills/figma-and-handoff` | 1.0.1 | — | TI |
| form-design | webdesign · `skills/form-design` | 1.0.1 | — | TI |
| hero-section-design | webdesign · `skills/hero-section-design` | 1.0.1 | — | TI |
| homepage-design | webdesign · `skills/homepage-design` | 1.0.1 | — | TI |
| industry-website-designs | webdesign · `skills/industry-website-designs` | 1.0.1 | — | TI |
| landing-page-design | webdesign · `skills/landing-page-design` | 1.0.1 | — | TI |
| layout-and-grids | webdesign · `skills/layout-and-grids` | 1.0.1 | — | TI |
| moodboard-inspiration | webdesign · `skills/moodboard-inspiration` | 1.0.1 | — | TI |
| motion-and-interactions | webdesign · `skills/motion-and-interactions` | 1.0.1 | — | TI |
| navigation-design | webdesign · `skills/navigation-design` | 1.0.1 | — | TI |
| portfolio-design | webdesign · `skills/portfolio-design` | 1.0.1 | — | TI |
| recommended-tools | webdesign · `skills/recommended-tools` | 1.0.1 | — | TID |
| responsive-design | webdesign · `skills/responsive-design` | 1.0.1 | — | TI |
| seo-friendly-design | webdesign · `skills/seo-friendly-design` | 1.0.1 | — | TI |
| site-structure | webdesign · `skills/site-structure` | 1.0.1 | — | TIO |
| visual-assets | webdesign · `skills/visual-assets` | 1.0.1 | — | TI |
| web-accessibility | webdesign · `skills/web-accessibility` | 1.0.1 | — | TI |
| web-design | webdesign · `skills/web-design` | 1.0.1 | — | TIOQ |
| web-design-business | webdesign · `skills/web-design-business` | 1.0.1 | — | TI |
| web-design-help | webdesign · `skills/web-design-help` | 1.0.1 | — | TI |
| web-typography | webdesign · `skills/web-typography` | 1.0.1 | — | TI |
| web-ux | webdesign · `skills/web-ux` | 1.0.1 | — | TI |
| website-copy | webdesign · `skills/website-copy` | 1.0.1 | — | TI |
| website-mockup | webdesign · `skills/website-mockup` | 1.0.1 | — | TI |
| website-redesign | webdesign · `skills/website-redesign` | 1.0.1 | — | TI |
| website-wireframes | webdesign · `skills/website-wireframes` | 1.0.1 | — | TI |
| create-pet | work-pets · `skills/create-pet` | 0.1.6 | — | TQ |
| pets | work-pets · `skills/pets` | 0.1.6 | — | T |
| update-pet | work-pets · `skills/update-pet` | 0.1.6 | — | TQ |
| write-like-me | write-like-me · `skills/write-like-me` | 0.1.1 | — | T |
