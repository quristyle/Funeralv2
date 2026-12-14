# admin/ — 운영 제어판

`JSini.AdminConsole` 한 벌. `admin.jsini.co.kr` 에서 운영 MSA 컨테이너를 켜고
끈다. 무엇을 하고 왜 그렇게 생겼는지는 [docs/msa-console.md](../docs/msa-console.md).

여기 코드를 만질 때 지켜야 하는 것은 하나다.

## 아무것도 참조하지 않는다

csproj 에 `ProjectReference` 도 `PackageReference` 도 **한 줄도 없다.**
`Microsoft.NET.Sdk.Web` 이 주는 것만 쓴다.

이 앱이 필요한 순간은 **다른 것이 죽은 순간**이다. `Common/` 한 줄이 EF Core 와
DB 접속을 데려오고, 그 DB 가 안 뜨는 날이 바로 이 화면을 열어야 하는 날이다.

그래서 여기서는 평소에 당연한 것들을 일부러 안 쓴다 — 공통 응답 모양도, 공통
인증도, 공통 시각 도우미(`AppTime`)도 없다. 아쉬우면 **베껴 넣는다.** 스무 줄을
베끼는 값이 의존 한 줄의 값보다 싸다.

화면도 같다. `wwwroot` 세 장(`index.html` · `console.css` · `console.js`)이고
프레임워크 · CDN · 글꼴을 바깥에서 받아 오지 않는다.

같은 까닭으로 `microservices/` 가 아니라 여기 있다 — 섞어 두면 언젠가 옆
서비스의 참조가 복사되어 들어온다.

## 서비스를 더하면

`ServiceCatalog` 에 한 줄 더해 한국어 이름과 역할을 적는다. **안 적어도 화면에는
나온다** — 모르는 이름은 compose 이름 그대로 맨 뒤에 놓는다. 숨기면 새로 더한
서비스가 제어판에서만 「없는 것」이 되어 버린다.
