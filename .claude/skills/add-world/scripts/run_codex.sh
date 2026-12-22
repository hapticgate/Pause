#!/bin/bash
# run_codex.sh -- launch ONE headless Codex art job in its own jj workspace, through the repo's lock script.
#
#   .claude/skills/add-world/scripts/run_codex.sh <job-name> <prompt.md> [ref-image ...]
#
# Creates the jj workspace /Volumes/DeveloperStorage/workspaces/Pause/ws-codex-<job-name> on a fresh master@origin (or on
# $BASE, a jj revision such as an unmerged art bookmark) and REUSES it as it is when it already exists (relaunching after a
# usage-limit stop must keep the files already written). Then, in the BACKGROUND, runs the repo's scripts/codex-art.sh
# (mkdir lock slots; CODEX_SLOTS defaults to 1 here = one Codex job at a time), which runs
#
#   codex exec -m gpt-5.6-luna --skip-git-repo-check -s workspace-write -C <workspace> -c model_reasoning_effort='"high"' [-i ref ...] -o <last.txt> - < prompt.md
#
# The prompt is on stdin via the "-" argument, and must contain an explicit "use image generation" line.
# Prints the workspace, log and last-message paths. Never run git mutations in a jj repo: the workspace is made with jj.
# Refs and earlier art that live in OTHER workspaces (an approved plan.png, the neighbour section's finished band) must be passed
# as ABSOLUTE -i paths (-i resolves against the shell cwd, not -C), or committed on the BASE revision.
# Codex cannot be messaged mid-run: if a job is off, let it finish or kill it and relaunch a narrower prompt, but LOOK AT THE
# OUTPUT FOLDER before calling a run stuck (a "stuck" run had already written its files).
# Codex shares the usage limit of the user's ChatGPT login and IMAGE GENERATION has its own cap (needs a paid plan: probe with a
# tiny image first; a 429 usage_limit_reached carries resets_at): a limit message in the log means "wait for the reset" (Codex stops
# mid-run), then relaunch the SAME prompt in the SAME workspace.
# Preflight: `codex --version` (0.179.0 on Dec 21) and `codex login status`. This script backgrounds codex with nohup: the tool's
# "completed" notice for THIS launcher is not the run finishing -- check `pgrep -f 'codex exec'` and the last.txt file.
# PR review jobs use -m gpt-6.2-astra read-only (tools/codex-pr-review.sh).
set -eu
job="${1:?job name}"; prompt="${2:?prompt file}"; shift 2
repo="${PAUSE_REPO:-/Users/sina/Developer/Pause}"
scratch="${SCRATCH:-/private/tmp/claude-501/-Users-sina-Developer-Pause/scratch}"
mkdir -p "$scratch"
wt="/Volumes/DeveloperStorage/workspaces/Pause/ws-codex-$job"
export PATH="/opt/homebrew/bin:$PATH"
if [ ! -d "$wt" ]; then (cd "$repo" && jj --no-pager git fetch >/dev/null 2>&1 || true; jj --no-pager workspace add "$wt" -r "${BASE:-master@origin}"); fi
CODEX_SLOTS="${CODEX_SLOTS:-1}" nohup "$repo/scripts/codex-art.sh" "$wt" "$prompt" "$scratch/codex_${job}_last.txt" "$@" > "$scratch/codex_${job}.log" 2>&1 &
echo "workspace: $wt"; echo "log:       $scratch/codex_${job}.log"; echo "last msg:  $scratch/codex_${job}_last.txt"; echo "pid:       $!"
