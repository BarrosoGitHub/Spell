@echo off
setlocal
cd /d "%~dp0" || exit /b 1
echo Close the Spell project in Unity before updating.
git lfs version || goto failed
set "branch="
for /f "delims=" %%i in ('git branch --show-current') do set "branch=%%i"
if not "%branch%"=="main" goto branch
git status --porcelain || goto failed
for /f "delims=" %%i in ('git status --porcelain') do goto dirty
git fetch origin main || goto failed
git merge-base --is-ancestor HEAD FETCH_HEAD || goto ahead
git merge --ff-only FETCH_HEAD || goto failed
git lfs pull origin || goto failed
echo Spell is up to date.
git log -1 --oneline
if /i not "%~1"=="--no-pause" pause
exit /b 0

:branch
echo Switch to main before running this updater.
goto failed
:dirty
echo Commit or stash local changes first, including untracked files.
goto failed
:ahead
echo Local commits need review. Push them or reconcile with origin/main first.
:failed
echo Update stopped. Check the message above.
if /i not "%~1"=="--no-pause" pause
exit /b 1
