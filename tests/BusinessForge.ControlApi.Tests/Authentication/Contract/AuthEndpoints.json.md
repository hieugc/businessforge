# Contract: POST /api/auth/register

**Source of truth**: [`contracts/auth-api.json`](../../contracts/auth-api.json) (JSON Create User Request schema) and `data-model.md` (User entity constraints).

**Implementation**: `src/BusinessForge.ControlApi/Auth/Endpoints/AuthEndpoints.cs` (POST `/api/auth/register`).

**Test evidence**: `tests/BusinessForge.ControlApi.Tests/Endpoints/RegisterEndpointTests.cs` (integration tests exercising the endpoint end-to-end).

## Request

`POST /api/auth/register` with `Content-Type: application/json`.

> **Ruling (T072)**: The contract file says `"auth": "none required"`, but `quickstart.md` Scenario 1 and the US1 goal ("admin only" per the contract's own `summary`) require an authenticated admin caller. The implementation uses `.RequireAuthorization()`. This document follows quickstart.md; the contract file's `auth` field is treated as an error in the contract artifact.

| Field      | Type   | Required     | Constraints                                                       |
|------------|--------|--------------|-------------------------------------------------------------------|
| username   | string | yes          | pattern `^[a-zA-Z0-9_-]+$`, minLength 2, maxLength 64             |
| password   | string | yes          | minLength 6                                                        |
| role       | string | no (default) | enum: `Viewer` \| `Editor` \| `Admin`; defaults to `Viewer`        |

## Responses

| Status | Meaning                                                                  |
|--------|--------------------------------------------------------------------------|
| 201    | User created. Body: `{ id, username, workspaceId, role }`.               |
| 400    | Validation failure (username pattern/length, password length, bad role). |
| 401    | Missing or invalid bearer token.                                         |
| 409    | Duplicate username within the caller's workspace (case-insensitive).     |

## Validation rules and test traceability

| Rule                                        | Expected       | Test in `RegisterEndpointTests.cs`                                |
|---------------------------------------------|----------------|-------------------------------------------------------------------|
| Valid admin request creates user            | 201, body has  | `Register_ValidAdminRequest_Returns201WithUser`                   |
| username length < 2                          | 400            | `Register_UsernameTooShort_Returns400`                            |
| username contains characters outside `[a-zA-Z0-9_-]` | 400    | `Register_UsernameWithInvalidCharacters_Returns400`               |
| password length < 6                          | 400            | `Register_ShortPassword_Returns400`                              |
| role not in enum                             | 400            | `Register_InvalidRole_Returns400`                                 |
| role omitted                                 | 201, role is `Viewer` | `Register_MissingRole_DefaultsToViewer`                       |
| Duplicate username (case-insensitive)        | 409            | `Register_DuplicateUsername_Returns409`                          |
| No bearer token                              | 401            | `Register_WithoutToken_Returns401`                               |

---

# Contract: POST /api/auth/login

**Source of truth**: [`contracts/auth-api.json`](../../contracts/auth-api.json) (Login Request/Response schemas) and `data-model.md` (User entity, TokenClaims).

**Implementation**: `src/BusinessForge.ControlApi/Auth/Endpoints/AuthEndpoints.cs` (POST `/api/auth/login`).

**Test evidence**: `tests/BusinessForge.ControlApi.Tests/Endpoints/LoginEndpointTests.cs` (integration tests exercising the endpoint end-to-end).

## Request

`POST /api/auth/login` with `Content-Type: application/json`.

> **Auth**: `none required` — this endpoint is public and accepts credentials directly.

| Field      | Type   | Required | Constraints                            |
|------------|--------|----------|----------------------------------------|
| username   | string | yes      | case-insensitive match to User.UserName |
| password   | string | yes      | validated via PBKDF2-SHA256 (100k iterations) |

## Responses

| Status | Meaning                                                                 |
|--------|-------------------------------------------------------------------------|
| 200    | Login successful. Body: `{ token: string (JWT), user: User }`          |
| 401    | Authentication failed (invalid credentials or membership revoked).     |

## Response Schema (200)

| Field | Type   | Description                                     |
|-------|--------|-------------------------------------------------|
| token | string | JWT bearer token (format: JWT, expires in 1 hour default) |
| user  | object | User entity without password hash: `{ id, username, workspaceId, role, isActive, createdAt }` |

## Validation rules and test traceability

| Rule                                            | Expected       | Test in `LoginEndpointTests.cs`                            |
|-------------------------------------------------|----------------|------------------------------------------------------------|
| Valid credentials returns token + user          | 200, body has  | `Login_WithValidCredentials_Returns200AndToken`            |
| Invalid password returns 401 (generic)          | 401            | `Login_WithInvalidPassword_Returns401`                     |
| Inactive user (IsActive=false) returns 401      | 401            | `Login_WhenUserInactive_Returns401`                        |
| JWT token contains `sub` claim (User.Id)        | token.sub      | `TokenService_GenerateToken_IncludesRequiredClaims`        |
| JWT token contains `unique_name` claim          | token.unique_name | `TokenService_GenerateToken_IncludesRequiredClaims`     |
| JWT token contains `workspace_id` claim         | token.workspace_id | `TokenService_GenerateToken_IncludesRequiredClaims`    |
| JWT token contains `role` claim                 | token.role     | `TokenService_GenerateToken_IncludesRequiredClaims`        |
| JWT token expires in ~1 hour                    | token.exp      | `TokenService_GenerateToken_ExpirationCorrect`             |
| JWT token has valid issuer/audience             | token.iss/aud  | `TokenService_GenerateToken_IssuerAudienceCorrect`         |
