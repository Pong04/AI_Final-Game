# 미니게임 4 단어 서버

Node.js 20.6 이상. 외부 패키지 설치 없이 실행한다.

1. `.env.example`을 같은 폴더의 `.env`로 복사한다.
2. `.env`의 `OPENAI_API_KEY`를 본인의 OpenAI API 키로 바꾼다. 키를 채팅에 보내거나 Unity Assets 안에 넣지 않는다.
3. 프로젝트 루트 PowerShell에서 실행한다.

```powershell
node --env-file=WordServer/.env WordServer/server.mjs
```

Unity의 `Assets/Resources/TypingWordApi.json`에는 중계 서버 주소만 들어간다. 로컬 기본 주소는 `http://127.0.0.1:8787/words`다. 로컬 HTTP 검증은 Unity 에디터 또는 Development Build에서 한다. 배포할 때는 HTTPS로 운영 중인 서버의 `/words` 주소로 변경하고 다시 빌드한다. 다른 사람의 PC에서 127.0.0.1은 그 사람의 PC를 뜻하므로 로컬 주소로 배포하면 예비 단어만 사용하게 된다.

배포 서버는 Node 서비스로 실행하고 앞단 HTTPS 프록시 및 서비스 사용자 인증/요청량 제한을 적용한다. 서버의 기본 바인딩은 로컬 전용이다. 외부 호스팅에서 필요한 경우 HOST=0.0.0.0으로 변경한다. 모델은 OPENAI_MODEL로 변경할 수 있다. API 사용에는 OpenAI API 키와 사용 가능한 API 크레딧이 필요하다.

한 판 시작 전에 한 번 요청하며 로딩 중에는 제한시간과 하트가 소모되지 않는다. 서버는 최대 120개, 한글 2~6글자, 중복 없는 대학/교수 관련 용어만 전달한다. 게임에서도 동일하게 검증하고 섞은 뒤 큐에서 하나씩 꺼내므로 한 판에서 같은 단어를 다시 출제하지 않는다. 서버는 60초 캐시와 30초 생성 간격을 적용한다. 매 판의 영구적인 비중복은 보장하지 않는다.

통신 실패, 키 미설정, 잘못된 응답, 유효 단어 부족 시 `TypingWordsFallback.json`의 예비 단어로 채워 정상 진행한다. 기본 설정(60초, 2초 간격)에 충분한 160개가 들어 있다. spawnInterval을 크게 줄이거나 playTime을 늘리는 경우 한 판 예상 출제 수보다 많은 예비 단어를 준비한다.

검증: `node --test WordServer/server.test.mjs`. 테스트는 가짜 OpenAI 응답을 사용해 실제 API 요금을 발생시키지 않는다.

공식 문서: https://developers.openai.com/api/docs/quickstart / https://developers.openai.com/api/docs/guides/structured-outputs
