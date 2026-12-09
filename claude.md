@verification_policy.md

# 작업 규칙

## 명세
- 우선순위: `GAME_DESIGN.md` §0 결정 > `spec/`(범위·수용 기준) > `tech/`(설계). `GLOSSARY.md`는 이름, `ART_SPEC.md`는 에셋의 기준이다.
- `PRD.md`·`PLANNING.md`는 초기 스냅샷, `RUN_LOG.md`는 이력이다. 그 안의 에이전트·지시서 절차, `.scratch/` 경로, 커밋 해시는 예전 저장소의 것이라 따르지 않는다.
- `tech/`는 단계별 서술이 겹친다. 늦은 단계가 이긴다(`tech/README.md` 읽기 규칙).
- 명세가 모호하거나 서로 어긋나면 임의로 정하지 말고 사용자에게 묻는다.

## 진행
- 작업마다 해당 수용 기준(F 번호)·TA를 밝히고 테스트로 연결한다.
- 빌드: `dotnet build AgentView.sln` / 테스트: `dotnet test AgentView.sln --no-build`
- 기준선(2026-12-09): 경고 0, 테스트 1,072 통과, 건너뜀 0.
- 개발 실행은 실제 프로필을 건드리지 않게 `README.md` "개발 실행"을 따른다.
- 에셋은 일부만 가져온 상태다. 필요한 것이 없으면 사용자에게 요청한다.
- 원격 push와 release 게시는 사용자 확인 뒤에 한다.
