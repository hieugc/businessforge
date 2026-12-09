# 09. Accessibility and responsive acceptance

Target [WCAG 2.2 AA](https://www.w3.org/TR/WCAG22/) for signed-out/sign-in, projects/creation, Workbench, generated shell and MCP app content within their supported viewports. This is a target for implementation, not a conformance claim.

| ID | Testable requirement | Verification |
| --- | --- | --- |
| A-01 Contrast, zoom and color | Normal text ≥4.5:1 and large ≥3:1 against actual surfaces. Relevant graphical boundaries/states ≥3:1. Do not communicate status only by color. Verify selected, focus, invalid, muted and disabled exceptions. | Review paired semantic tokens and computed styles; screen/fixture at normal and 200% zoom. |
| A-02 Keyboard / focus | All primary actions available with keyboard. Visible focus never hidden by header/save bar; meaningful DOM order and skip link; tab strip arrows/Home/End while Tab leaves the list. Disabled actions do not trap focus. | Exercise Sign In → Projects → Workbench → tab → save/return using keyboard only; test mobile and desktop. |
| A-03 Forms / overlays / errors | Labels remain visible, required intent and errors programmatically associated. On failed async call retain input and focus the first action/error intentionally. Dialog has a name, initial focus, trapped traversal, Escape and focus return to trigger or fallback. | Assert accessible roles/names and simulated `401/403/409/500`; inspect VoiceOver or NVDA for critical journey. |
| A-04 Graph alternative / motion | Every graph node/detail and relationship edit offered in a text/list/form path; no reliance on hover, drag or animation. Reduced motion applies to transitions and 3D fallback. | Use keyboard-only graph projection and simulated `prefers-reduced-motion`; verify accessible region label and node count. |
| A-05 Reflow / target sizes | Core controls intended 40px desktop and 44px touch; meet WCAG target-size rule or documented WCAG exception. No page-wide horizontal scrolling at 320 CSS px except intrinsically two-dimensional material confined to its labeled region. | Measure page/client widths; use local scroll region for code/ERD and keep surrounding controls visible. |

## Representative viewport matrix

| Size (CSS px) | Sign In / Projects | Workbench and generated app | MCP |
| --- | --- | --- | --- |
| 1440×900 | 440px form; 3-card row where content fits | Two panes, visible save/status; generated resource navigation always visible | Host panel max640px |
| 1024×768 | 2-card row; overflow labels wrap | Two panes only when both minimum sizes fit; inspect/save remain reachable | Host sizes 640 and 480 |
| 390×844 and 320 reflow | Single column, 16px gutter; use password manager without horizontal scroll | Tabs scroll locally; inspector follows main; save below content; generated menu dialog with focus return | 320px panel; actions wrap or stack |
| 1440×900 at 200% zoom | Effective reflow into smaller layout, no clipped labels | Article headings/controls can wrap; code/graphs scroll internally | Host handles framing, root content reflows |

Capture light screenshots only for v1. Include loading, empty, denial, validation error, stale/diff and success fixtures. No test depends on animations, active chat profile, account or machine-specific date.
