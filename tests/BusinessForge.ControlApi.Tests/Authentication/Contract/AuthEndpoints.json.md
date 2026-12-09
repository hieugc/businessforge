# Authentication Endpoint Contracts

[Authentication API](../../../../docs/contracts/auth-api.json) · [User management](../../../../docs/contracts/user-management-api.json) · [F-04 acceptance scenarios](../../../../docs/contracts/workspace-authentication.md)

## POST `/api/auth/register`

Requires a valid bearer token with the `Admin` role. The calling user's workspace is used for the new account.

Request JSON:

```json
{
  "username": "editor_1",
  "password": "EditorPass123!",
  "role": "Editor"
}
```

- `username`: required, 2–64 characters, matches `^[a-zA-Z0-9_-]+$`.
- `password`: required, minimum 6 characters.
- `role`: `Viewer`, `Editor`, or `Admin`; defaults to `Viewer` when omitted. Numeric enum values are rejected.
- Success: `201 Created`, body has `id`, `username`, `workspaceId`, `role`.
- Invalid input: `400`; duplicate username: `409`; missing/invalid token: `401`; authenticated non-admin: `403`.

## POST `/api/auth/login`

Does not require authentication.

Request JSON:

```json
{
  "username": "editor_1",
  "password": "EditorPass123!"
}
```

- Success: `200 OK`, body contains `token` (JWT) and `user` (`id`, `userName`, `workspaceId`, `role`, `createdAt`, `isActive`). Role is serialized as its name. Password hashes and identity security/concurrency stamps are never returned.
- Usernames are globally unique in the current file-backed identity store; registration in another workspace with the same username returns `409`.
- Invalid credentials, inactive user, or revoked membership: `401 Unauthorized` with no credential-specific details.

## Verification

Endpoint validation and response behavior are exercised by `RegisterEndpointTests` and `LoginEndpointTests`; authentication-to-protected-resource behavior is exercised by `UserStoriesTest_Us1_SigninAndAccessData`.
