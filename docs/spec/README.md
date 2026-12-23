# 기능 명세

기능마다 파일 하나다. 지금 동작을 적고, 만들지 않은 것은 따로 표시한다. 우선순위는 여기 없고 `docs/backlog.md`에 있다. 용어의 정식 이름은 `docs/design/GLOSSARY.md`가 정한다.

## 읽는 법

- `상태:` 줄이 지금 구현 정도를 말한다.
- `요구:`와 그 아래 절이 규칙이다. 값은 데이터 파일의 키와 기본값으로 적는다.
- `수용 기준`은 지금 지켜야 하는 것이다. 테스트는 `tests/*/Tester/F<번호>_*.cs`에서 찾는다. F22와 F23은 그 이름의 파일이 없고 `MenuModelTests`·`ResponseModelTests`·`ReplyAndMenuTests`, `Desktop*Tests`에 있다.
- "만들지 않은 것의 기준", "…이 생기면 적용할 기준" 묶음은 아직 코드가 없는 부분이다. 만들 때 기준으로 쓴다.
- 코드와 어긋나는 것을 찾으면 명세를 고치거나 `docs/open_decisions.md`에 적는다.

## 목록

Claude Code 연동

| ID | 파일 | 기능 | 상태 |
|---|---|---|---|
| F1 | `F01-session-detect.md` | 세션·에이전트 감지와 상태 판별 | 구현됨 |
| F2 | `F02-mapping.md` | 세션↔캐릭터·호기 매핑 | 구현됨. 휴직 없음, 즐겨찾기·개명은 화면 없음 |
| F13 | `F13-summary-bar.md` | 요약 띠 | 구현됨. 일부 설정은 화면 없음 |
| F22 | `F22-control-surface.md` | 우클릭 메뉴·응답 창·터미널 점프 | 구현됨. 응답 창은 내용 확인과 터미널 점프만 |
| F16 | `F16-onboarding-hooks.md` | 온보딩과 훅 설치 | 구현됨 |
| F15 | `F15-privacy.md` | 프라이버시 | 구현됨 |

바탕화면 캐릭터

| ID | 파일 | 기능 | 상태 |
|---|---|---|---|
| F23 | `F23-desktop-mode.md` | 바탕화면 모드 | 구현됨. 주 모니터만 |
| F4 | `F04-characters.md` | 캐릭터 | 구현됨 |
| F10 | `F10-abstract-talk.md` | 캐릭터끼리 잡담 | 구현됨(바탕화면에서만) |
| F25 | `F25-llm-talk.md` | 캐릭터끼리 LLM 대화 | 코드 없음. API 키를 등록해야 켜진다 |
| F9 | `F09-affection.md` | 애정과 지목 행동 | 규칙 구현됨. 화면은 말 걸기·간식·쓰다듬기만 |
| F8 | `F08-mood.md` | 기분(심심함 척도) | 구현됨 |

게임

| ID | 파일 | 기능 | 상태 |
|---|---|---|---|
| F3 | `F03-tokens-currency.md` | 토큰→재화 | 구현됨. 안락도 보정 없음 |
| F5 | `F05-recruit.md` | 충원 | 구현됨. 인원 상한은 꺼 둠 |
| F6 | `F06-dorm.md` | 숙소 | 엔진만. 화면은 가려 둠 |
| F7 | `F07-decorate.md` | 꾸미기 | 간식만 화면 있음. 격자 배치 없음 |
| F12 | `F12-skill-xp.md` | 숙련 경험치 | 계산·저장만 |
| F21 | `F21-dorm-window.md` | 숙소 창 | 코드 없음 |

기반

| ID | 파일 | 기능 | 상태 |
|---|---|---|---|
| F14 | `F14-save.md` | 세이브 | 구현됨 |
| F20 | `F20-data.md` | 데이터 파일 | 구현됨 |
| F24 | `F24-rule-pack.md` | 룰 팩 텍스트 엔진 | 코드 없음 |
| F17 | `F17-idle-perf.md` | 유휴 성능 | 읽기 방식 구현됨. CPU는 재지 않음 |
| F18 | `F18-app-offline.md` | 앱 꺼짐 처리 | 구현됨 |
| F19 | `F19-time.md` | 시간 흐름 | 구현됨 |

연대기(F11)는 한참 뒤에 다룰 아이디어라 `docs/archive/F11-chronicle.md`로 옮겼다. 기록하는 코드는 남아 있고 `chronicle.jsonl`에 계속 쓴다. 다른 명세의 "(F11)"은 그 파일을 가리킨다.
