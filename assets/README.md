# 에셋

빌드하면 이 폴더가 실행 파일 옆 `assets\`로 복사된다. 출처는 `CREDITS.md`.

```
characters/<캐릭터 id>/<스킨 id>/
  portrait.png        초상화
  rig/                chibi-rig 캐릭터 폴더 (없어도 된다)
    character.json
    images/
    animations/
effects/              화면 효과 그림. 여러 장이면 폴더 하나에 번호 두 자리(bat_00.png)
sounds/               효과음
furniture/  ui/       가구·화면 그림
```

`rig/` 안의 파일 이름은 `character.json`과 동작 파일이 가리키므로 바꾸지 않는다.
