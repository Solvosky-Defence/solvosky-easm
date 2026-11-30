# ADR 0005: Own user model with proven security building blocks (instead of full ASP.NET Core Identity)

Date: 2026-11-29
Status: Accepted (changes DEVELOPMENT-PLAN task B2 wording "ASP.NET Core Identity on PostgreSQL")

## Context
The Login & User Management spec v1.0 needs: account states with a restricted activation session, mandatory TOTP for
every role, one organisation per customer user, two separate login surfaces (customer `/login`, CPanel `/admin/login`),
throttling instead of permanent lockout, and JWT + rotating refresh tokens for a SPA.
Full ASP.NET Core Identity (`IdentityDbContext`, `UserManager`, `SignInManager`) is built around cookie sign-in and its
own table set (roles, claims, logins, tokens). Most of it would be unused or worked around, and its lockout and
two-factor flows do not match the spec.

## Decision
- **Own `User` entity** (schema `identity`) and `Organization` (schema `tenancy`) with explicit states and rules in the
  domain; tables and check constraints in our EF Core model.
- **Reuse reviewed primitives, never write our own cryptography:**
  - Password hashing: `PasswordHasher` from `Microsoft.Extensions.Identity.Core` (PBKDF2-HMAC-SHA512, v3 format),
    210,000 iterations (OWASP), automatic re-hash when parameters change.
  - Randomness: `RandomNumberGenerator` only.
  - TOTP: RFC 6238 (HMAC-SHA1, 6 digits, 30 s) implemented against the RFC test vectors, with replay protection (stage 2).
  - MFA secret encryption: ASP.NET Core Data Protection with the key ring in the database (stage 2, SEC-DATA-03/04).
  - Tokens: `Microsoft.AspNetCore.Authentication.JwtBearer` for validation (stage 2).
- No default administrator and no password in code: the first Super Admin is created by the operator command
  `create-super-admin` (B14).

## Consequences
- Fewer tables and no unused features; every rule from the spec is visible in our code and covered by tests.
- We own the sign-in flow, so it must be tested thoroughly (unit + integration + isolation tests, B12) and reviewed
  against OWASP ASVS V2/V3 before release.
- If an external identity provider (SSO/SAML/OIDC) is needed later, it is added as an additional sign-in method
  mapping to the same `User` entity.
