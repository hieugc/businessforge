# F-04 · Workspace authentication and permissions

The Control API authenticates workspace users with ASP.NET Core Identity and JWT Bearer. An administrator provisions the first account through bootstrap configuration. Subsequent registrations require an authenticated workspace administrator. [Authentication API](auth-api.json) · [User management API](user-management-api.json)

| Scenario | Expected result |
| --- | --- |
| Sign in and access a protected route (FR-001, FR-003) | A valid account receives a time-limited bearer token. Calling `/api/auth/me` identifies the caller and workspace. The login response exposes only the public user projection. |
| Reject invalid credentials and tokens (FR-002, FR-009, FR-010) | Unknown users and wrong passwords receive the same 401. A missing, expired or invalid token gives 401 on protected routes. The health probe and login remain public. Passwords are stored as hashes. |
| Register or manage a user (FR-008) | Only Admin can create accounts, assign roles or revoke membership in the caller's workspace. Registration rejects a duplicate username with 409 and invalid input with 400. |
| Enforce role policies (FR-004, FR-005) | Viewer can read projects. Editor can also create projects and change settings. Editor and Viewer receive 403 for Admin operations. |
| Isolate workspaces (FR-006, FR-007) | Each user and project belongs to one workspace. A user can read projects in their workspace. Lists omit foreign projects, a foreign project read returns 404 and an attempted foreign write leaves the resource unchanged. |
| Recheck access after a change | Following a role change, the next request must honor the current role. A previously issued token must no longer grant access after membership revocation or loss of the token's workspace membership. |

The login response fields are `token` and `user`. The public user fields are `id`, `userName`, `workspaceId`, `role`, `createdAt` and `isActive`. Registration returns `id`, `username`, `workspaceId` and `role`. [Endpoint examples](../../tests/BusinessForge.ControlApi.Tests/Authentication/Contract/AuthEndpoints.json.md)

The user-management contract specifies HTTP 204 after successful removal. The current handler returns HTTP 200 with a message. Keep this difference visible when checking client compatibility. [User management contract](user-management-api.json) · [Control API handler](../../src/BusinessForge.ControlApi/Endpoints/UserEndpoints.cs)

## Verification

FR-012 uses ASP.NET Core Identity and JWT Bearer from the approved platform stack. For FR-011, use the authentication and authorization suites for bootstrap, sign-in, role enforcement, membership revocation and two-workspace isolation. Registration and login endpoint tests cover input errors and the public response fields. [Authentication tests](../../tests/BusinessForge.ControlApi.Tests/Authentication/Integration/) · [Authorization tests](../../tests/BusinessForge.ControlApi.Tests/Authorization/Integration/) · [Registration tests](../../tests/BusinessForge.ControlApi.Tests/Endpoints/RegisterEndpointTests.cs) · [Login tests](../../tests/BusinessForge.ControlApi.Tests/Endpoints/LoginEndpointTests.cs)

The original 53-item F-04 checklist is retained in Git for acceptance reviews. Retrieve it with `git show 0a9af96:docs/merlin/AUTH-CHECKLIST.md`.
