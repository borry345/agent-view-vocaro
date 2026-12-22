# 아직 코드가 없는 기능의 설계

숙소 창(F21), 가구 격자 배치(F7의 일부), 룰 팩(F24)은 명세만 있고 코드가 없다. 만들 때 다시 정하지 않아도 되도록 정해 둔 형식과 계산을 적는다. 만들면서 바뀔 수 있다. 무엇을 해야 하는지는 각 명세가 기준이다.

## 방의 좌표 (F6, F21)

- 원점 (0,0)은 뒷벽에 붙은 맨 왼쪽 칸. x는 왼쪽 → 오른쪽, z는 뒷벽 → 화면 앞.
- 등급을 올리면 너비 W(오른쪽)와 깊이 D(앞쪽)만 늘어난다. 놓여 있던 가구의 좌표는 그대로 쓴다.
- 등급별 크기 기본값: 10×8, 12×10, 14×12, 16×13, 18×14.
- 문은 뒷벽의 1열 × 3행이고 문 앞 칸 `(문 열, 0)`에는 가구를 놓을 수 없다(걸을 수는 있다). 모든 등급의 문 열은 같아야 한다.
- 걸을 수 있는 칸 = 바닥 − 바닥 가구가 차지한 칸. 카펫과 벽 장식은 줄이지 않는다.

`dorm.json`(다음 판):

```
grades[]     {grade, char_cap, size:[W,D], door:{col}, upgrade_cost, upgrade_duration_min}
geometry     {tile:[96,48], wall_height:192, wall_row_px:64}     벽 행 수 = 192/64 = 3
start_layout {floor:[{def_id,x,z,flipped}], wall:[{def_id,col,row}], wallpaper, floor_surface}
ample_ratio 0.6, cramped_ratio 0.3      걸을 수 있는 비율이 0.3 미만이면 "비좁음"
```

## 가구 격자 배치 (F7)

`furniture.json`(다음 판)의 한 줄:

```
{id, name_key, part, set_id, price, comfort, tags, footprint:[w,d], cells:[n,m],
 points:[{dx,dz,pose,dir,dy,overlay,modes,capacity}], special, kind,
 sprite:{file,height,flippable,overlay,variants}}
```

- `part`: `wallpaper | floor | carpet | floor_furniture | wall_deco`
- `kind`: `desk | seat | bed | table | storage | special | deco`. 일하는 자리는 `desk`다.
- `special`: null, `{kind:"background", effect:"sky"}`, `{kind:"event", event_id, cooldown_sec, gather:[1,2]}`
- 지금 파일에서 바꾸는 법: `slot:floor` → `floor_furniture`, `slot:wall` → `wall_deco`, `use:work` → `kind:desk`, `pose` → `points[0].pose`. id는 그대로 둔다.
- `sets.json`: `sets[]{id, name_key, members, bonus}`, `partial{threshold:0.5, ratio:0.5}`

놓을 수 있는지는 순수 함수 하나(`Placement.Validate`)가 판정한다.

- 안 되는 이유: 종류가 맞지 않음, 방 밖, 겹침, 문 앞, 카펫이 너무 작음(최소 2×2), 뒤집을 수 없음.
- 카펫은 가구 밑에 깔 수 있다. 겹침은 카펫끼리만 본다.
- 벽 칸 `(c, r)`: c는 0부터 W−1, r은 아래부터 센다. 문 칸과 겹치면 겹침이다. 뒷벽 줄(z=0)의 바닥 가구는 벽 칸을 차지하지 않는다.
- 뒤집기: 자리 `(dx, dz)` → `(w−1−dx, dz)`, 방향 left ↔ right. 차지하는 칸이 같으므로 다시 판정하지 않는다. 글자가 있는 가구는 뒤집지 않는다.

안락도:

- 안락도 = Σ(가구 안락도 × 같은 가구의 k번째 계수) + 세트 보너스. 계수 기본값은 `[1, 0.5, 0.25]`.
- 환산 배율 = `1 + bonus_max(0.10) × clamp(안락도, 0, cap) / cap`. 정수(만분율)로 계산한다.
- 지금 코드는 `min(합, comfort_cap)`만 하고 기분 변화 속도에만 쓴다(`Core/Game/Economy`).

세이브 4판:

- `furniture[].placed`: `{part:"floor", x, z, flipped}`, `{part:"wall", col, row}`, `{part:"carpet", x, z, w, d}`, null(보관함) 중 하나.
- `dorm.surfaces{wallpaper, floor}`: 벽지와 바닥도 `furniture[]`의 한 개다.
- 3 → 4: 시작 가구는 `start_layout`의 자리에 놓고(같은 가구는 첫 개만) 나머지는 보관함으로 보낸다. 빠진 시작 가구는 무료로 준다. 겹치면 보관함으로 보낸다. 주인과 id는 지키고 재화는 바꾸지 않는다. 원본은 `save.v3.bak.json`으로 남긴다.

## 숙소 창 (F21)

창:

- 테두리 없는 불투명 창. 작업 표시줄에 보인다. 투명 창으로 하지 않는 것은 다시 그리는 비용 때문이다.
- 크기 = 방 그림 × 배율 + 위쪽 표시줄. 배율은 0.5, 0.75(기본), 1.0. 화면보다 크면 보일 때만 한 단계 낮추고 저장한 값은 그대로 둔다.

그리기(원근 없음. `tw`×`th`는 칸 크기, `Hw`는 벽 높이):

- 칸의 왼쪽 위 = `(tw·x, Hw + th·z)`. 방 그림 = `(tw·W, Hw + th·D)`. 1등급이면 960×576.
- 가구의 기준점 = 차지한 칸의 앞 변 왼쪽 끝 `(tw·x0, Hw + th·(z0+d))`.
- 벽 칸의 왼쪽 아래 = `(tw·c, Hw − 64·r)`.
- 순서: 하늘 → 벽지·문 → 벽 장식 → 바닥 → 카펫 → 가구와 캐릭터 → 가구 덮개 → 집힌 캐릭터 → 말풍선 → 표시줄.
- 가구와 캐릭터는 한 목록으로 앞뒤를 정한다. 가구는 `z0+d`, 캐릭터는 발의 z. 같으면 가구가 먼저이고, 가구에 앉은 캐릭터는 그 가구 바로 다음이다.
- 바뀌지 않는 층(벽, 바닥, 가구)은 배치·등급·시간대가 바뀔 때만 한 장으로 굽는다. 움직이는 층만 타이머로 그리고, 창이 최소화되면 멈춘다.
- 벽지는 칸 폭으로 반복한다. 바닥 무늬는 `(x, z)`의 해시로 고른다. 카펫은 9조각. 하늘은 창문 벽 칸 안에만 `assets/sky/<시간대>.png`를 그린다.

움직임:

- 길 찾기는 4방향 A*(대각선 없음). 가구 안의 자리는 옆의 걸을 수 있는 칸까지 간 뒤 한 칸 들어간다. 길이 없으면 그 행동을 버린다.
- 보는 방향은 가로로 움직인 쪽. 앞뒤로만 걸으면 직전 방향을 유지한다. 왼쪽은 그림을 좌우로 뒤집는다.
- 불려 나올 자리는 앞 변에서 길이 가장 짧은 빈칸. 널 캐릭터가 기다리는 자리는 문 옆 칸(왼쪽 먼저). 몸이 나타나고 사라지는 곳은 문 앞 칸.
- 책상은 일하는 캐릭터를 정렬 순으로 세워 나눠 준다. 일하는 캐릭터 집합이 바뀔 때만 다시 계산한다.
- `behavior.json`(새 파일): 상태 → 행동 표, 자유 행동 가중치, `transition_delay_sec`, `walk_tiles_per_sec`, `ai_tick_ms`, `near_radius_tiles`.

끌어 옮기기:

- 집을 대상은 직전에 그린 몸 중 가장 앞의 것부터 본다. 클릭과 끌기의 구별은 `Core/Control/DragGesture`(있다)를 쓴다.
- 놓은 결과는 "제자리로", "가구 자리 쓰기", "서 있기" 셋이다. 가장 가까운 칸이 둘이면 z가 작은 쪽, 다음은 x가 작은 쪽. 벽에 놓으면 뒷벽 줄에 선다.
- 게임 상태는 바꾸지 않는다(`Engine`을 부르지 않는다).

정할 것: 캐릭터 몸은 바탕화면 캐릭터가 쓰는 리그(`ChibiRig.Wpf`, `App/Desktop/RigBody`)를 그대로 쓸지 정해야 한다. 예전 설계는 자체 `rig.json` 형식이었고 그 도구는 저장소에 없다.

## 룰 팩 (F24)

- 팩 파일: `Data/Default/packs/<팩>.json`

  ```
  {"schema_version":2, "pack":"<이름>", "symbols":{"<심볼>":[{"id", "text", "weight", "when"}]}}
  ```

- 사용자 패치: `%APPDATA%\agentview\data\packs\`

  ```
  {"schema_version":2, "pack":"<이름>", "patch":true,
   "ops":[{"op":"append","symbol","option"}, {"op":"replace","id","option"}, {"op":"remove","id"}]}
  ```

  `append`의 심볼이 없으면 만든다. `replace`·`remove`의 id가 없으면 그 패치 파일은 실패다.
- 첫 팩: `dialogue`, `chatter`, `chronicle`, `guide`, `furniture_events`. 심볼 이름은 `[a-z0-9_.]+`.
- `when`의 값: 문자열이면 앞 두 글자가 연산(`>=`, `<=` 등)이고 없으면 같음. 배열이면 "이 중 하나". `count_range`만 `[최소, 최대]`(양끝 포함). `weekday`는 mon~sun.
- 본문의 `[심볼]`은 같은 팩에 그 심볼이 있을 때만 참조이고 없으면 글자 그대로 둔다. 읽을 때 순환과 깊이 8 초과를 검사한다.
- 문맥에 값이 없는 `{토큰}`은 빈 문자열로 두고 경고를 한 번 남긴다. 치환기 하나가 룰 팩과 `strings`를 모두 맡는다.
- 최근에 쓴 것 피하기: `rulepacks.recent_k`개를 (팩, 심볼)마다 기억한다. 피하고 남는 것이 없으면 가장 오래된 것부터 허용한다. 저장하지 않는다.
- 지금 파일에서 옮기는 법:
  - 대사: 심볼 `<행동>.<반응>`. `min_stage`는 `">=a"`, `max_stage`는 `"<=b"`.
  - 잡담: 줄마다 심볼 `chatter.<종류>.<n>`. 아이콘은 `chatter.json`에 남긴다.
  - 연대기: 심볼 `chronicle.<종류>`. 자막 설정과 파일 회전 설정은 `chronicle.json`에 남긴다.

## 응답 창에서 허용·거부하기 (F22의 일부)

지금 훅은 관찰만 한다. 응답 창의 단추로 Claude Code에 답을 돌려주려면 훅이 동기로 기다려야 한다. 설계만 있고, 훅이 기다리는 동안 프롬프트가 얼마나 늦어지는지 재지 않아 만들지 않았다.

- Claude Code에 돌려주는 형식(2026-11-12 공식 문서, `hooks_official_2026-11-12.md`):
  - 허락 요청: `{"hookSpecificOutput":{"hookEventName":"PermissionRequest","decision":{"behavior":"allow"|"deny"}}}`
  - 질문에 답: PreToolUse에서 `permissionDecision:"allow"`와 함께 `updatedInput`에 원래 `questions`와 `answers{질문 문장: 선택지}`를 넣는다.
- 훅 ↔ 앱: 양방향 파이프(단일 인스턴스 이름 + `-decide`). 요청 한 줄, 응답 한 줄(`allow | deny | answer | none`). 앱이 없거나 시간이 넘으면 훅은 아무것도 출력하지 않고 끝나고, 터미널에 원래 대화상자가 뜬다.
- 데이터 키 `l2_enabled`의 기본값은 꺼짐으로 가정했다.
