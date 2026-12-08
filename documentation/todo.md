# RatCache: status against the SRS

Checked against `documentation/RatCache_SRS.docx` and `main` on 2026-12-04.
Both test suites pass: 98 .NET tests and 42 CLI tests. The site is live at <https://ratcache.cloud>.

**All Must requirements are done.** What's left is two Shoulds, the Coulds and some document cleanup.

## Already done

- **Accounts (FR-1.1 to 1.6, 1.8):** register, sign in and out, 14-day session cookie, change password, delete account, and create and revoke API tokens. Works in the API and on the web pages.
- **Paste CRUD (FR-2.1 to 2.7, 2.9):** create, view, raw view, edit, delete, my pastes, and the copy and share buttons.
- **Visibility and expiry (FR-3.1 to 3.3, 3.5, 3.6):** public, unlisted and private (private needs an account), all 6 expiry choices, a background job that deletes expired pastes every 10 minutes, and the recent-pastes page and `GET /api/pastes/recent`.
- **Highlighting (FR-4.1 to 4.4):** language dropdown, all 14 languages, highlight.js and line numbers.
- **Web pages (FR-5.1, 5.2, 5.4):** home, paste view, edit, my pastes and account, plus a dark theme.
- **CLI (FR-6.1 to 6.6):** every command in §5.3, plus `ping`.
- **Admin (FR-7.1):** list usernames in `RatCache:AdminUsernames` (env var `RatCache__AdminUsernames__0`) and restart. Admins can delete any paste.
- **Deployment (NFR-1.1, 1.3):** UpCloud server, Caddy with Let's Encrypt (HTTP redirects to HTTPS), the encryption key in an environment file outside the repo, a fixed database path, a systemd service and forwarded-headers middleware. Described in the Deployment section of `development.md`.
- **Security and errors:**
  - AES-256-GCM encryption, with the key kept outside the database (NFR-1.2, 1.3).
  - No paste content or passwords in logs (NFR-1.4).
  - bcrypt with cost 12 and a 12-character minimum password (NFR-2.1, 2.2).
  - Sign-in locked for 15 minutes after 5 wrong passwords in a row (NFR-2.3).
  - The same error for a wrong username or password (NFR-2.4).
  - Secure cookie flags and CSRF protection (NFR-2.5).
  - Only hashes of API tokens are stored (NFR-2.6).
  - Input validation: size limits, empty-paste check, HTML escaping, EF Core's parameterized queries and server-side checks (NFR-3.1 to 3.5).
  - 10 anonymous pastes per minute per IP, returning a 429 with `Retry-After` and the JSON error body (NFR-3.6).
  - Error handling: JSON error bodies, the same not-found page for missing, expired and private pastes, request IDs in logs, and CLI errors on stderr (NFR-4.1 to 4.5).
  - 10-character random paste IDs (NFR-5.2).
- **Maintainability (NFR-6.1, 6.2):** `development.md` covers local setup and deployment, and the README covers using the site and the CLI. A fresh clone took about 1 minute to set up when we timed it on 2026-12-04. Every API endpoint has tests.
- **Repo cleanup:** the `out/` publish folder and the stray `rate-limiting.patch` were removed from git.
- **Rat logo:** the nav logo links to the rat game at `/game/`.

## To do, in order

### Should

1. [ ] **Phone-width check (FR-5.3).** There's a 640 px breakpoint in `app.css`, but nobody has checked each page at 360 px yet. Open devtools at 360 px and check every page. The my pastes table and the row of three dropdowns on the home page are the likely trouble spots.
2. [ ] **Load test (NFR-5.1).** Test with 50 concurrent users and check that 95% of create and view requests take under 500 ms. Run it against ratcache.cloud (using a signed-in token, or the anonymous limit of 10 per minute will block the creates) and commit the results as evidence.

### Could (easiest first)

3. [ ] **Daily database backup (NFR-5.3).** Not confirmed on the server. It's `sqlite3 /var/lib/ratcache/ratcache.db ".backup ..."` in a daily cron job, keeping the last few copies.
4. [ ] **Burn after reading (FR-3.4).** This needs a new column and migration.
5. [ ] **One-time delete link for anonymous pastes (FR-2.8).** This needs a delete-token hash column. If you also do item 4, put both columns in one migration.
6. [ ] **Disable an account (FR-7.2).** Both the session check and the token check would need to reject disabled users, and there's no admin page yet.
7. [ ] **Password reset by email (FR-1.7).** The SRS says it's fine to drop this, and registration has no email field, so this is the most work.

Back up the live database before deploying any of items 4 to 7, because each one adds a migration.

### Wrap-up

8. [ ] **Spec and SRS clean-up.**
    - `Project Specification Doc.pdf` still has email in FR-1.1, FR-1.2 and NFR-3.5 (FR-1.1 and FR-1.2 are Musts). The SRS dropped email, so regenerate the PDF from the SRS or delete it.
    - The SRS still says "Draft · October 22". §6 is called "Open Questions (answered)", says the limits are "proposed defaults", and NFR-3.5 mentions an email format.
    - The spec's GitHub link points to `mkmcgrath/ratnest`. The repo is `mkmcgrath/ratcache`.
