### F4. 캐릭터

- 캐릭터 풀 = `characters.json`의 `characters[]`(10행: `miku, rin, len, luka, kaito, meiko, teto, neru, una,
  adachi_rei`[기본 id]). 행 필드: `id`, `name_key`, `default_skin`, `skins[]`(1차 1개), `sprite_dir`,
  `credit_group`, `dialogue_set`. 널 캐릭터는 이 배열에 없고 `null_character` 객체(실루엣 스프라이트, 이름 키
  `null.name` = "(미배정)")로 따로 둔다.
- 명단(세이브 `roster[]`): `{char_id, joined_at, join_seq, skin_id, display_name|null}`. 첫 실행 = `miku` 1명.
- 고아 처리(R14): 로드 시 풀에 없는 `roster` 항목은 `orphan=true` 런타임 표시만 붙이고 세이브에서는 지우지 않는다.
  화면 숨김·충원 후보 제외. 풀에 돌아오면 자동 복원. 복원으로 명단 인원이 현재 숙소 등급의 캐릭터 상한을 넘어도 허용한다
  (기존 캐릭터를 다시 숨기지 않음, 새 충원만 상한으로 막힘)(O).

TA
- TA4-1: 데이터 로더가 `characters`의 id 중복, `default_skin`이 `skins`에 없음, `credit_group`이 `credits.json`에
  없음을 검증 실패로 처리한다.
- TA4-2: 고아 캐릭터가 있는 세이브를 로드·저장해도 그 항목이 바이트 단위로 보존된다(알 수 없는 필드 포함).

