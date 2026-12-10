---
name: businessforge-defensive-review
description: Use when reviewing first-party BusinessForge source for security controls or defensive assurance of AI and MCP boundaries.
---

# Defensive code and AI review

Read the [repo security checklist](../../../docs/engineering-guidelines/security-guidelines.md). Use [OWASP ASVS](https://owasp.org/www-project-application-security-verification-standard/) and [OWASP AISVS](https://aisvs.owasp.org/) as control references. See the [registry](../../../docs/engineering-guidelines/skill-registry.md) for the upstream Playbook source and decision not to install either full autonomous bundle.

- Identify trust boundaries, data, actions and authorization. Review allowed first-party files, existing tests and redacted evidence. For LLM/MCP, require explicit tool scope, untrusted-document isolation, approval for consequential actions, logging and secret redaction.
- Report severity, source location, control, proposed remediation and a safe acceptance assertion. Do not write an exploit, reproduce a vulnerability as an attack sequence, package offensive automation, scan third parties, or run upstream scripts.
- Example: show that an authorized editor can read its workspace resource and an unrelated viewer cannot; check logs contain no token. Report NotRun if evidence is missing.
