#!/usr/bin/env bash
# Sincroniza a develop com a main, depois de um "Rebase and merge" na main (release ou hotfix).
# Uso: scripts/sync-branches.sh
#
# Sempre age no repositório onde o script está, não no diretório atual, e só se o origin for o EarMerge.
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.." || exit 1
case $(git remote get-url origin 2>/dev/null) in
    */EarMerge | */EarMerge.git) ;;
    *) echo "FALHA: o origin deste clone não é o EarMerge" >&2; exit 1 ;;
esac

git fetch origin --prune || exit 1
if ! git diff --quiet || ! git diff --cached --quiet; then
    echo "FALHA: working tree com alterações, faça commit ou stash antes" >&2
    exit 1
fi

# 1. develop: só realinha se TODOS os commits dela já estão na main (git cherry mostra '-').
#    Se aparecer '+', há trabalho novo na develop: não mexe e mostra o comando manual.
if ! git rev-parse --verify -q origin/develop >/dev/null; then
    echo "AVISO: origin/develop não existe; pulei a develop"
elif git cherry origin/main origin/develop | grep -q '^+' \
    || git cherry origin/main develop 2>/dev/null | grep -q '^+'; then
    echo "AVISO: a develop tem commits que a main não tem; pulei a develop"
    echo "       para trazer a main: git switch develop && git rebase origin/main && git push --force-with-lease origin develop"
elif git push --force-with-lease="develop:$(git rev-parse origin/develop)" origin origin/main:refs/heads/develop; then
    if [ "$(git branch --show-current)" = develop ]; then
        git reset --hard origin/main
    else
        # update-ref só move a branch; "git branch -f" trocaria o upstream dela para origin/main.
        git update-ref refs/heads/develop refs/remotes/origin/main
    fi
    echo "OK: develop = main"
else
    echo "FALHA: não consegui atualizar a develop"
fi

# 2. main local acompanha a origin/main, só se for fast-forward.
if [ "$(git branch --show-current)" = main ]; then
    git merge --ff-only origin/main
elif git merge-base --is-ancestor main origin/main 2>/dev/null; then
    git update-ref refs/heads/main refs/remotes/origin/main
fi

# 3. termina na develop, com o upstream em origin/develop.
git switch develop && git branch --set-upstream-to=origin/develop develop
