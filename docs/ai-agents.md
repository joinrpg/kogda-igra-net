# Настройка AI-агентов

Инструкции для агентов — в корневом [AGENTS.md](../AGENTS.md). [CLAUDE.md](../CLAUDE.md) только
подключает его импортом `@AGENTS.md` и добавляет пару замечаний для Claude Code.

## Скиллы и субагенты

Общие для всех инструментов каталоги:

- [`.agents/skills/`](../.agents/skills/) — скиллы (пока пусто);
- [`.agents/agents/`](../.agents/agents/) — субагенты, сейчас там `pr-reviewer` для обязательного
  ревью PR и ADR.

Claude Code ищет их в `.claude/skills/` и `.claude/agents/` — это **симлинки** на `.agents/*`.
Чтобы git выгрузил их симлинками, а не текстовыми файлами с путём, нужны:

- на Windows — включённый режим разработчика;
- `git config --global core.symlinks true` **до** клонирования (git записывает `core.symlinks`
  в `.git/config` клона при `git clone`, глобальная настройка после этого уже не действует).

Если клон уже сделан без них:

```bash
git config core.symlinks true
rm .claude/skills .claude/agents
git checkout -- .claude/skills .claude/agents
```

## MCP: cwm-roslyn-navigator

Roslyn-навигатор по C#-коду прописан в [`.mcp.json`](../.mcp.json) и запускается локальным
dotnet-инструментом из [`.config/dotnet-tools.json`](../.config/dotnet-tools.json). На свежем клоне:

```bash
dotnet tool restore
```

Без этого сервер не поднимется. Новый MCP-сервер подхватывается только при старте сессии агента.
`DOTNET_ROLL_FORWARD=LatestMajor` в `.mcp.json` нужен, чтобы инструмент запускался на более новом
рантайме, чем тот, под который он собран.

## Разрешения

[`.claude/settings.json`](../.claude/settings.json) — общие разрешения Claude Code для репозитория.
`gh pr merge` (и `gh pr -R`/`--repo`, где флаг перед подкомандой прячет `merge`) вынесены в `ask`:
мердж — решение человека. Каждое правило записано дважды — `Bash(...)` и `PowerShell(...)`: на
Windows Claude Code запускает команды и через PowerShell, а правила `Bash(...)` на него не действуют.
Новое правило добавлять в обоих вариантах. Личные правила — в `.claude/settings.local.json`, он в `.gitignore`.
