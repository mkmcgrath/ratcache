# ratcache

ratcache is a simple pastebin. Paste text or code, get a short link, and share it. Use it in your browser at **<https://ratcache.cloud>**, or from your terminal with the `ratcache` command

- Share any paste with its own link
- Syntax highlighting for 15 languages, with line numbers
- Public, unlisted or private pastes
- Optional expiry, from 10 minutes to never
- Every paste is encrypted at rest
- Dark mode

## Contents

1. [Using the website](#using-the-website)
2. [Accounts](#accounts)
3. [Set up the command line](#set-up-the-command-line)
4. [Command line reference](#command-line-reference)
5. [Limits](#limits)
6. [For developers](#for-developers)

## Using the website

1. Open <https://ratcache.cloud>.
2. Type or paste your text. A title is optional.
3. Pick a **language** (for highlighting), a **visibility** and when it **expires**.
4. Press **create paste**. On the paste's page, use **copy link** to share it.

| Visibility | Who can read it | Listed under **recent** |
|---|---|---|
| public | anyone | yes |
| unlisted | anyone with the link | no |
| private | only you, signed in (needs an account) | no |

Each paste page also has **copy text**, **copy raw link** and a **raw** view with the plain text only.

## Accounts

You don't need an account to create or read pastes. With one, you can:

- see your pastes under **my pastes**
- edit and delete them (anonymous pastes can't be edited or deleted by you)
- make private pastes
- paste up to 5 MB instead of 1 MB

To register, open <https://ratcache.cloud/account> and fill in the **register** form. Usernames are 3 to 32 characters (letters, numbers, `_` and `-`). Passwords are at least 12 characters.

**There is no email on your account, so a forgotten password can't be reset.** Save it somewhere safe.

Five wrong passwords in a row lock the account for 15 minutes. The account page is also where you change your password, manage API tokens and delete your account.

## Set up the command line

Do these steps once on each computer. You don't need to run a server or download the source yourself.

### 1. Install the prerequisites

You need Python 3.10 or newer, Git and [pipx](https://pipx.pypa.io/).

| System | Command |
|---|---|
| Debian, Ubuntu | `sudo apt install python3 git pipx` |
| Fedora | `sudo dnf install python3 git pipx` |
| macOS (Homebrew) | `brew install python git pipx` |
| Windows | install [Python](https://www.python.org/downloads/) and [Git](https://git-scm.com/downloads), then run `py -m pip install --user pipx` |

Then run `pipx ensurepath` (on Windows, `py -m pipx ensurepath`) and open a new terminal.

### 2. Install `ratcache`

```bash
pipx install "git+https://github.com/mkmcgrath/ratcache.git#subdirectory=cli"
ratcache --version
ratcache ping       # https://ratcache.cloud: ok
```

The command talks to ratcache.cloud with no configuration.

If you get `command not found`, run `pipx ensurepath` again and open a new terminal.

### 3. Sign in to your account

[Register on the website](#accounts) first; the command line can't create accounts. Then:

```bash
ratcache login
# username: yourname
# password:            (nothing shows as you type)
# signed in to https://ratcache.cloud as yourname
```

Use the same username and password as on the website. You don't need to create or copy an API token: `login` does that for you.

### 4. Check that it's linked

```bash
echo "hello from my terminal" | ratcache --visibility private --expire 10m
ratcache list
```

The first command prints a link. The second lists your pastes, including that one. It also shows under **my pastes** on the website, and expires after 10 minutes.

### How the sign-in works

- Your password is never saved. `login` saves an API token in `~/.config/ratcache/config.json` (`%APPDATA%\ratcache\config.json` on Windows). On Linux and macOS only you can read the file. Treat it like a password.
- You stay signed in until you run `ratcache logout` or revoke the token.
- Each computer gets its own token, listed on the [account page](https://ratcache.cloud/account) as `cli on <computer name>`. If you lose a computer, revoke its token there. Changing your password does **not** revoke tokens.
- The token is only ever sent to the server that issued it.

For scripts, pipe the password in with `ratcache login -u yourname --password-stdin`.

### Common messages

| Message | What to do |
|---|---|
| `could not reach ...` | Check your internet connection and that <https://ratcache.cloud> opens in your browser. If the address shown isn't ratcache.cloud, see the next paragraph. |
| `sign in first: ratcache login` | Run `ratcache login`. |
| `you're signed in to X, not Y` | `RATCACHE_URL` differs from the server you signed in to. Unset the variable, or run `ratcache login` again. |
| `Wrong username or password.` | Check that you can sign in on the website with the same details. |
| `Too many failed sign-ins.` | Wait the number of minutes shown, then try again. |
| `your saved login was rejected` | The token was revoked. Run `ratcache login` again. |

**If the command talks to the wrong server** (such as `localhost`): it uses `RATCACHE_URL` if set, otherwise the server you last signed in to, otherwise ratcache.cloud. Remove the `RATCACHE_URL` variable if you set one. If you once signed in to another server, delete the config file named under [How the sign-in works](#how-the-sign-in-works), then run `ratcache login`. Copies installed before the default changed also need updating (below).

To update the command, run the install command from step 2 with `--force` added after `install`. To remove it, run `ratcache logout`, then `pipx uninstall ratcache`.

## Command line reference

```bash
ratcache notes.txt                          # paste a file, print its link
cat error.log | ratcache --expire 1h        # paste from a pipe
ratcache main.py --visibility unlisted      # language is guessed from .py
ratcache get Ab3dE9fGh1                     # print a paste's text (an ID or a full link works)
ratcache get Ab3dE9fGh1 > saved.txt
ratcache list                               # your pastes
ratcache edit Ab3dE9fGh1 new.txt            # replace the content
ratcache edit Ab3dE9fGh1 --expire never     # or just change options
ratcache delete Ab3dE9fGh1
```

| Command | Does | Needs sign-in |
|---|---|---|
| `ratcache [file]` | Create a paste from a file or a pipe and print its link | no |
| `ratcache get <id or link>` | Print a paste's raw text | only for your private pastes |
| `ratcache login` / `logout` | Sign in / sign out and revoke the token | |
| `ratcache list` | List your pastes | yes |
| `ratcache edit <id> [file]` | Replace a paste's content (`-` reads from a pipe) or change its options | yes |
| `ratcache delete <id>` | Delete a paste | yes |
| `ratcache ping` | Check that the server is reachable | no |

Options for creating and editing:

| Option | Values |
|---|---|
| `--title` | any text (`--title ""` removes it when editing) |
| `--lang` | `text bash c cpp css go html java javascript json markdown python rust sql yaml` |
| `--visibility` | `public` (the default), `unlisted` or `private` (needs sign-in) |
| `--expire` | `10m`, `1h`, `1d`, `1w`, `1mo`, `never` (the default) |

**Pastes are public unless you say otherwise**, and public pastes appear on the [recent](https://ratcache.cloud/recent) page. Add `--visibility unlisted` or `private` for anything you don't want listed.

If a file has the same name as a command (such as `list`), write it as `./list`. Links and text go to stdout; messages and errors go to stderr. Exit status: 0 success, 1 failure (including "not signed in"), 2 bad usage.

## Limits

| | Without an account | Signed in |
|---|---|---|
| Largest paste | 1 MB | 5 MB |
| New pastes | 10 per minute per IP address | no limit |

Pastes must be text (UTF-8).

## For developers

To run your own copy, run the tests, deploy or contribute, see [documentation/development.md](documentation/development.md).

## Contributors

Matthew McGrath, Corbin Probasco, Andrew Lawrence, Adam Sheridan
