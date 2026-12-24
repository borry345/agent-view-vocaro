# 에셋

빌드하면 이 폴더가 실행 파일 옆 `assets\`로 복사된다. 출처는 `CREDITS.md`.

```
characters/<캐릭터 id>/<스킨 id>/
  portrait.png        초상화
  original.png        리그를 만든 원본 그림 (쓰지 않는다)
  rig/                chibi-rig 캐릭터 폴더 (없어도 된다)
    character.json
    images/
    animations/
effects/              화면 효과 그림. 이어지는 장면은 폴더 하나에 번호 두 자리(bonk/bat_00.png),
                      종류가 여럿이면 폴더 하나에 이름으로(notes/note_blue.png)
sounds/               효과음
furniture/  ui/       가구·화면 그림
```

`rig/` 안의 파일 이름은 `character.json`과 동작 파일이 가리키므로 바꾸지 않는다.
