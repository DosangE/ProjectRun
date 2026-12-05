# ProtoHarness — 에이전트 지침 (Codex·Antigravity 진입점)

## 규칙 본문은 여기 없다

**작업 전에 `CLAUDE.md` 를 읽어라.** 금지선(§0), 목적·경로·형태(§1), 기존 자산 우선(§2),
구현 전 합의(§3), 추측 금지·실증 의무(§4), 실패는 시끄럽게(§5), 조회 모드(§6),
서브에이전트(§7), 응답 형식(§8), 브랜치(§9) 가 거기서 시작한다.
작업별 절차(만들기·형태·코드 규칙·검증·조회 라우터·서브에이전트 운영·브랜치 규칙과 병합 조건)는 `docs/RULES/` 에 있다.
이것도 사본이 아니라 CLAUDE.md 에서 **옮겨 간 일부**이며, 언제 무엇을 읽는지는 `CLAUDE.md` 맨 위 표가 정한다.

이 파일은 **일부러 사본이 아니다.** 같은 규칙의 사본을 둘로 두면 반드시 어긋난다.
실제로 2026-08-25에 사본을 만든 지 3분 만에 §3-1 개정이 한쪽에만 반영되어 갈라졌다.
→ `docs/DECISIONS.md`

**규칙을 고칠 때는 그 규칙이 있는 한 곳(`CLAUDE.md` 또는 `docs/RULES/`)만 고친다.** 이 파일에 규칙을 옮겨 적지 마라.

**Orca 에서 연 세션이면** — 작업 배정·모델·노력은 `docs/RULES/SUBAGENTS.md` §7-0, 메인이 아닌 트리(서브 트리)에서 할 수 있는 것은 `docs/RULES/BRANCHING.md` §9-4 6 을 먼저 읽어라. 메인 트리 경로가 아니면 Unity·Blender MCP 를 부르지 않는다. Antigravity 세션은 훅이 MCP 도구(`call_mcp_tool`·`mcp_<서버>_<도구>`·`list_resources`·`read_resource`)를 보고 서브 트리에서 거부한다(2026-12-03 시범·Codex 리뷰). Codex 세션의 훅은 MCP 호출을 보지 못한다(`.codex/hooks.json` 매처) — 규칙으로 지킨다.

---

## Codex·Antigravity 도구 사실

Codex 에이전트 정의(`.codex/agents/*.toml` 은 생성물), MCP 설정·승인, 훅 동작, `agy` 권한·거부 규칙, 확인 못 한 것 → `docs/RULES/CODEX-AGY.md`. Codex·Antigravity 의 설정·훅·MCP 승인을 다루거나 그 동작을 단정하기 전, 에이전트 정의를 고치기 전, Codex 로 검증 에이전트를 돌리기 전에 읽는다.
