# Authentication Endpoint Contracts

Source contract: `specs/001-workspace-authentication-permissions/contracts/auth-api.json`.

## POST `/api/auth/register`

Requires a valid bearer token. The calling user's workspace is used for the new account.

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
- `role`: `Viewer`, `Editor`, or `Admin`; defaults to `Viewer` when omitted.
- Success: `201 Created`, body has `id`, `username`, `workspaceId`, `role`.
- Invalid input: `400`; duplicate username in workspace: `409`; missing token: `401`.

## POST `/api/auth/login`

Does not require authentication.

Request JSON:

```json
{
  "username": "editor_1",
  "password": "EditorPass123!"
}
```

- Success: `200 OK`, body contains `token` (JWT) and `user` (`id`, `userName`, `workspaceId`, `role`, `createdAt`, `isActive`). Password hashes are never returned.
- Invalid credentials, inactive user, or revoked membership: `401 Unauthorized` with no credential-specific details.

## Verification

Endpoint validation and response behavior are exercised by `RegisterEndpointTests` and `LoginEndpointTests`; authentication-to-protected-resource behavior is exercised by `UserStoriesTest_Us1_SigninAndAccessData`.
