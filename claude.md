@verification_policy.md

# 작업 규칙

## 명세
- 우선순위: `GAME_DESIGN.md` §0 결정 > `spec/`(범위·수용 기준) > `tech/`(설계). `GLOSSARY.md`는 이름, `ART_SPEC.md`는 에셋의 기준이다.
- `PRD.md`·`PLANNING.md`는 초기 스냅샷, 문서에 나오는 `RUN_LOG.md`는 예전 이력으로 저장소에서 뺐다. 그 에이전트·지시서 절차, `.scratch/` 경로, 커밋 해시는 예전 저장소의 것이라 따르지 않는다.
- `tech/`는 단계별 서술이 겹친다. 늦은 단계가 이긴다(`tech/README.md` 읽기 규칙).
- 임의로 정한 것과 문서끼리 어긋나는 것은 `docs/open_decisions.md`에 적고 진행한다(사용자가 나중에 한 번에 본다). 되돌리기 어렵거나 진행이 막히는 것만 바로 묻는다.

## 화면 기준
- UI 작업 전에 `../view-sample/`(`user.md`, `character.md`, `mockup/index.html`)을 보고, 만든 화면은 목업과 나란히 비교한다. 글로 된 명세와 어긋나면 묻는다.
- `src/`의 현행 화면은 사용자 의도와 달라 다시 기획한 1차 결과물이다. 모양의 기준으로 삼지 않는다.
- `../asset-sample/`의 그림은 참고용 타 게임 자료다. 저장소와 배포물에 넣지 않는다.

## 진행
- 작업마다 해당 수용 기준(F 번호)·TA를 밝히고 테스트로 연결한다.
- 빌드: `dotnet build AgentView.sln` / 테스트: `dotnet test AgentView.sln --no-build`
- 기준선(2026-12-10): 경고 0, 테스트 1,409 통과, 건너뜀 0.
- 개발 실행은 실제 프로필을 건드리지 않게 `README.md` "개발 실행"을 따른다.
- 에셋은 일부만 가져온 상태다. 필요한 것이 없으면 사용자에게 요청한다.
- 원격 push와 release 게시는 사용자 확인 뒤에 한다.
