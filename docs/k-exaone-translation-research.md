# K-EXAONE API 기반 영문 번역 도입 제반사항 및 MSA 적용 조사

> 조사 기준일: 2026-12-16
> 대상 시스템: Funeralv2 (JSini 관리 포털 · 장례식장 관리 시스템 MSA)

LG AI연구원의 **K-EXAONE API**(`k-exaone_v2.5`)를 영문 번역 기능에 도입하기 위해 필요한 **AI 이용 제반사항**(스펙·인증·요금·약관·보안·한도·대안 경로)과 **우리 MSA(`Funeralv2`)에 적용할 때 필요한 아키텍처·코드·설정·운영 변경 사항**을 조사한 문서다.

---

## 1. 핵심 요약 (Executive Summary)

| 항목 | 조사 결과 | 도입 시 핵심 판단 포인트 |
|---|---|---|
| **호환성** | **OpenAI API 완전 호환** (`https://api.exaone.ai/v1/chat/completions`) | `AIAgentServer`의 기존 OpenAI 경로를 그대로 재사용 가능 (신규 SDK 불필요) |
| **모델 특성** | `k-exaone_v2.5` (750B/31B MoE, 512K 컨텍스트, 한·영 이중언어 특화) | **상시 추론(Reasoning) 모델**이며 기본값이 `reasoning_effort: "max"` → 번역용은 `"low"` 명시 필수 |
| **요금 / 약관** | 공식 플랫폼(`docs.exaone.ai`)은 **현재 무료**, 단 **비상업·기술검증 약관** | **상용 서비스(SaaS) 직접 적용 전 약관 확인 또는 상용 계약 / Apache 2.0 기반 파트너 API(FriendliAI 등) 검토 필수** |
| **운영 제약** | API Key **발급 후 30일 자동 만료**, 90일 미접속 시 휴면 비활성화, 일일 한도 제한 | 운영 적용 시 30일 키 교체 자동 알림·절차 필수 (만료 `401`은 현행 자동 전환 대상이 아님) |
| **자체 호스팅** | K-EXAONE 오픈웨이트는 **Apache 2.0** (상업 이용 가능) | 750B MoE는 멀티노드 H200급 필요 → 현행 사내 LLM 장비(`RTX 3090 ×2`, 48GB VRAM)에는 탑재 불가 |
| **MSA 영향도** | `AIAgentServer`에 다중 공급자·사용량 DB·상태 화면 기반 완비 | `reasoning_effort` 전달, Rate Limit 헤더 확장, **일반 영문 번역 전용 엔드포인트 분리**, `Privacy.razor` 갱신 필요 |
| **DB 변경** | `scom.ai_usage_logs`의 `provider_key`·`feature`·`model` 모두 `text` | 기본 연동에는 **DB DDL 변경 불필요** (번역 캐시 테이블 신설 시에만 별도 SQL 필요) |

---

## 2. K-EXAONE API 이용에 필요한 제반사항

### 2.1 모델 개요 및 기술 스펙

LG AI연구원이 EXAONE API Platform을 통해 제공하는 대표 모델 **K-EXAONE 2.5**(`k-exaone_v2.5`)의 사양은 다음과 같다.

- **아키텍처**: MoE (Mixture-of-Experts) — 전체 파라미터 **750B**, 활성 파라미터 **31B**
- **모달리티**: 텍스트 전용 (Text-only)
- **컨텍스트 윈도우**: **524,288 토큰** (약 512K 토큰, 입력 + 출력/추론 합산 상한)
- **지식 컷오프**: 2026년 1월
- **언어 및 번역 특성**:
  - 한국어와 영어를 중심으로 고도화된 사후학습(Post-training) 및 강화학습이 적용된 이중언어(Bilingual) 강점 모델로, 한국어 조사·어미·문맥 뉘앙스를 자연스러운 영문으로 옮기는 작업에 적합하다.
  - **상시 추론(Reasoning) 구조**: 답변 생성 전 내부 사고 과정을 거치며 추론 기능을 완전히 끌 수는 없다. 추론 강도는 `reasoning_effort`로 조절한다.

### 2.2 계정 가입 · API 키 발급 · 인증

1. **포털 접속 및 가입**: [EXAONE API Platform (`https://docs.exaone.ai`)](https://docs.exaone.ai) 회원가입 및 로그인
2. **키 생성**: `My Profile > API Key` 메뉴에서 `API Key 생성하기` 실행 (`sk-...` 형식)
   - 보안상 발급 직후 1회만 전체 키가 표시되므로 즉시 별도 보안 저장소에 보관해야 한다.
3. **인증 방식**: 표준 HTTP Bearer 토큰 헤더 사용
   - `Authorization: Bearer <EXAONE_API_KEY>` (누락·오류·만료 시 HTTP `401 Unauthorized`)
4. **키 수명 및 계정 유지 조건 (⚠️ 운영 핵심 주의사항)**:
   - **API 키 유효기간은 발급일로부터 30일**이며, 만료 시 자동 비활성화된다.
   - 플랫폼에 **90일 이상 로그인하지 않으면 휴면 계정 전환**과 함께 키가 비활성화될 수 있다.

### 2.3 API 엔드포인트 및 요청/응답 규격

OpenAI Chat Completions 호환 규격을 따르므로 표준 HTTP 클라이언트나 OpenAI SDK로 호출한다.

- **Base URL**: `https://api.exaone.ai/v1`
- **대화/번역 엔드포인트**: `POST https://api.exaone.ai/v1/chat/completions`
- **모델 목록 엔드포인트**: `GET https://api.exaone.ai/v1/models`
- **모델 식별자**: `k-exaone_v2.5` (플랫폼 업데이트에 따라 버전 ID 변경 가능하므로 적용 직전 `/v1/models`로 확인 권장)

#### 영문 번역 호출 시 핵심 파라미터

| 파라미터 | 권장값 (영문 번역 기준) | 주의사항 |
|---|---|---|
| `model` | `"k-exaone_v2.5"` | 최신 제공 ID 확인 필요 |
| `temperature` | `0.1` ~ `0.3` | 번역 일관성·정확성 확보 (창의성 억제) |
| `reasoning_effort` | **`"low"`** | 지원값: `"low"` · `"high"` · `"max"`. **기본값이 `"max"`**이므로 생략하면 단순 번역에도 긴 지연과 과도한 추론 토큰 소모 발생 |
| `max_tokens` | **2048 ~ 4096 이상** | **내부 추론 토큰 + 최종 번역 출력 토큰을 함께 소비**함. 작게 설정하면 추론 중 예산 소진으로 `content`가 빈 채 `finish_reason: "length"` 반환 |
| `stream` / `stream_options` | 필요 시 `{"include_usage": true}` | 스트리밍 마지막 청크에 토큰 사용량(`usage`) 포함 |

#### 호출 예시 (cURL)

```bash
curl -X POST 'https://api.exaone.ai/v1/chat/completions' \
  -H "Authorization: Bearer $EXAONE_API_KEY" \
  -H 'Content-Type: application/json' \
  -d '{
    "model": "k-exaone_v2.5",
    "temperature": 0.1,
    "max_tokens": 2048,
    "reasoning_effort": "low",
    "messages": [
      {
        "role": "system",
        "content": "You are a professional Korean-to-English translator. Output only the natural English translation without explanations."
      },
      {
        "role": "user",
        "content": "고인 정보 및 빈소 현황을 관리합니다."
      }
    ]
  }'
```

#### 응답 구조 특이사항

- 내부 추론 과정은 최종 답변과 분리되어 **`choices[0].message.reasoning_content`** (스트리밍 시 `delta.reasoning_content`)에 담기고, 최종 번역문은 `content`에 반환된다.
- 토큰 사용량(`usage`)에 추론 소모분인 `reasoning_tokens`가 별도 계상된다.

### 2.4 호출 한도(Rate Limit) 및 오류 처리

- **기본 할당량**: 무료 계정 기준 초기 일일 호출 한도가 비교적 낮게(예: 일 100회 내외 수준, 프로필의 이용 기록 분석 선택 동의 여부·정책 시기에 따라 차등 변동) 설정되어 있어 대량 일괄 번역이나 공개 트래픽 직접 연결에는 부적합하다.
- **오류 코드**:
  - `401 Unauthorized`: 키 누락·오류·**30일 만료**
  - `400 Bad Request`: 파라미터 오류 또는 입력+`max_tokens`가 524,288 토큰 초과
  - `429 Too Many Requests`: 초당/분당/일당 호출 한도 초과
- **응답 헤더 (표준 `x-ratelimit-*`와 다름)**:
  - 한도: `x-second-rate-limit`, `x-minute-rate-limit`, `x-day-rate-limit`
  - 잔량: `x-second-rate-limit-remaining`, `x-minute-rate-limit-remaining`, `x-day-rate-limit-remaining`
  - 대기 시간: `retry-after`, `retry-after-ms`

### 2.5 요금 · 라이선스 · 이용약관 · 데이터 보안 (도입 전 필수 검토)

1. **공식 EXAONE API Platform (`api.exaone.ai`)의 약관 제약**:
   - 현재 무료로 개방되어 있으나, 약관상 기본 목적은 **비상업적 연구·개발·기술 검증(PoC)**이다.
   - 생성 결과물이나 API 호출 기능을 자사 상용 제품/유료 SaaS에 무단 통합하거나 제3자에게 재제공하는 행위는 약관 위반 소지가 있다.
   - 무료 개방 종료 및 유료 전환 일정이 사전 고정되어 있지 않아 SLA(가용성 보장)를 전제로 한 상용 의존은 위험하다.
2. **데이터 보안 및 개인정보**:
   - 무료 기술 검증 플랫폼 특성상 입력 프롬프트가 서비스 운영·모델 개선에 활용될 수 있다.
   - 장례식장 시스템 특성상 **고인·상주 실명, 연락처, 주민/계좌 정보, 고객사 내부 기밀 문서, 운영 로그 원문** 등 민감 정보는 외부 무료 API로 전송하지 않도록 원천 차단하거나 마스킹해야 한다.

### 2.6 K-EXAONE 이용 경로별 비교 (상용화 대안 포함)

| 구분 | ① 공식 API Platform (`api.exaone.ai`) | ② 상용 추론 파트너 API (예: FriendliAI) | ③ 사내 자체 호스팅 (vLLM / SGLang) |
|---|---|---|---|
| **라이선스 / 상용 가능 여부** | 비상업·기술검증 중심 (**상용 시 별도 계약/확인 필요**) | 오픈웨이트 **Apache 2.0** 기반 상용 서빙 (**상용 가능**) | 오픈웨이트 **Apache 2.0** (**상용 가능**) |
| **비용 구조** | 현재 무료 (향후 정책 변동 가능) | 서버레스 토큰 종량제 (1M 토큰당 과금) 또는 전용 GPU 시간당 과금 | 초기 GPU 서버 투자 + 전력/운영비 |
| **호출 한도 / 키 관리** | 일일 한도 제한, **30일 키 자동 만료** | 계약·티어별 높은 처리량, 상시 API 키 | 사내 장비 한도 외 제한 없음 |
| **데이터 보안** | 외부 전송(개선 활용 가능성 유의) | 파트너 데이터 비학습(Zero Data Retention) 약관 선택 가능 | **최상** (완전 내부망, 외부 유출 0) |
| **우리 인프라 적합성** | 즉시 PoC 가능 | OpenAI 호환으로 즉시 상용 연동 가능 | 750B MoE는 멀티노드 H200급 필요 → 현행 사내 `llm` 장비(`RTX 3090 ×2`, 48GB VRAM) 탑재 불가 |
| **권장 용도** | 사내 개발 테스트 · PoC · 비민감 문구 검증 | **상용 서비스 영문 번역 실운영 (가장 현실적)** | 소형 양자화 EXAONE 계열 검토 시에만 해당 |

---

## 3. 우리 MSA (`Funeralv2`)에 적용함에 필요한 사항

### 3.1 현행 MSA AI 아키텍처 및 번역 경로 실사 결과

우리 시스템은 이미 **`AIAgentServer` (:5029)** 를 단일 AI 허브로 두고 다중 OpenAI 호환 공급자를 통합 관리하는 구조가 완성되어 있다.

```
Blazor 포털 (:5557, BFF) / 백엔드 서비스
   │  (인증 JWT → 게이트웨이가 X-User-Id 주입)
   ▼
ApiGateway (:5265)  ── ai-cluster (ActivityTimeout: 5분, /api/ai/{**catch-all})
   │
   ▼
AIAgentServer (:5029)
   ├── AiProviderRegistry   (jsini · groq · openrouter · gemini · anthropic)
   ├── LLMService           (OpenAI 호환 전송 · 자동 전환 · 모델 쿨다운 · ReasoningFilter)
   ├── AiUsageLog           (scom.ai_usage_logs 적재 — provider_key/feature/model 모두 text)
   └── 기존 번역 관련 엔드포인트
        ├── GET  /api/ai/suggest-code   (한글 → SNAKE_CASE 또는 자연어 영문 1줄)
        ├── GET  /api/ai/suggest-i18n   (다국어 키 → ko/en 1줄, 현재 UI 미연동)
        └── POST /api/ai/translate      (줄 목록 번호 번역 — 개발 로그 전용 프롬프트)
```

- **장점**: `OpenAI` 호환 전송기(`LLMService.SendOnceAsync`), 상태 화면(`/admin/status/server`, `/projmng/ai/dashboard`), 사용량 통계(`/admin/status/ai-usage`), 정밀 확인(`POST /api/ai/health/deep?provider=...`)이 공급자 목록을 동적으로 읽으므로 **기반 인프라를 새로 만들 필요가 없다**.
- **하지만 그대로 설정만 추가하면 부딪히는 구체적 제약이 6가지 있다.** 아래 항목을 반드시 함께 처리해야 한다.

---

### 3.2 `AIAgentServer` 설정 및 코드 변경 필요 사항

#### (1) 공급자 설정 추가 — ⚠️ 키 이름에 하이픈(`-`) 사용 금지

- 대상 파일: `microservices/AIAgentServer/appsettings.json` (`AI:Providers`)
- **핵심 함정**: `deploy/docker/docker-compose.prod.yml`의 컨테이너 진입점이 `/bin/sh -c`이므로 **하이픈(`-`)이 들어간 환경변수는 셸이 버린다** (`mcp_cluster`·`ai_upload_cluster`가 하이픈을 피한 것과 동일한 이유).
- 따라서 공급자 키는 `k-exaone` 대신 **`kexaone` 또는 `exaone`** 처럼 영소문자·밑줄만 사용해야 `AI__Providers__kexaone__ApiKey` 환경변수 주입이 깨지지 않는다.
- 권장 설정 초안:

```json
"kexaone": {
  "DisplayName": "K-EXAONE 2.5",
  "ApiBase": "https://api.exaone.ai/v1/chat/completions",
  "ApiKey": "__SET_IN_appsettings.Local.json__",
  "Model": "k-exaone_v2.5",
  "Effort": "low",
  "MaxTokens": 4096,
  "TimeoutSeconds": 120,
  "AllowAutoFailover": false,
  "MaxRequestsPerDay": 80,
  "AllowModelChoice": false,
  "MaxHistoryChars": 0
}
```

- `AllowAutoFailover: false` 권장 이유: 공식 무료 API의 낮은 일일 한도와 30일 만료·약관 제약 때문에, 로컬 LLM(`jsini`)이 꺼졌을 때 일반 AI쳇 대화가 전부 K-EXAONE으로 흘러 들어가 번역용 한도를 소진하지 않도록 격리해야 한다.
- 번역 전용 기본 공급자 지정 키(예: `AI:TranslationProvider: "kexaone"`)를 별도로 두면 일반 채팅 기본 공급자(`AI:DefaultProvider: "jsini"`)에 영향을 주지 않고 번역 요청만 K-EXAONE으로 보낼 수 있다.

#### (2) OpenAI 경로에 `reasoning_effort` 파라미터 전달 추가

- 대상 파일:
  - `microservices/AIAgentServer/DTOs/OpenAIDTOs.cs` (`OpenAIRequest`)
  - `microservices/AIAgentServer/Services/AiProviderRegistry.cs` (`AiProvider.Effort` 주석 및 활용 범위 확장)
  - `microservices/AIAgentServer/Services/LLMService.cs` (`BuildRequest`)
- **현행 문제**: `AiProvider.Effort`는 현재 `AnthropicTransport`에서만 쓰이고 `OpenAIRequest`에는 `reasoning_effort` 필드가 없다. 이대로 K-EXAONE을 부르면 기본값 `max`로 동작해 응답이 느리고 추론 토큰이 폭증한다.
- **필요 변경**: `OpenAIRequest`에 `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? reasoning_effort { get; set; }`를 추가하고, `BuildRequest`에서 `provider.Effort`가 비어 있지 않을 때만 값을 싣는다(기존 `jsini`·`groq`·`openrouter`·`gemini`는 `Effort`가 비어 있으므로 직렬화에서 빠져 기존 호환성 100% 유지).

#### (3) `maxTokenCap` 및 빈 응답(`content == ""`) 방어

- 대상 파일: `microservices/AIAgentServer/Services/LLMService.cs`
- **현행 문제**: `BuildRequest`는 `Math.Min(maxTokenCap.Value, provider.MaxTokens)`로 상한을 자른다.
  - `SuggestCommonCodeAsync` / `SuggestI18nTranslationAsync`: `maxTokenCap = 1000`
  - `TranslateAsync`: `maxTokenCap = 3000`
- K-EXAONE은 추론 토큰도 `max_tokens` 예산에서 차감하므로, `maxTokenCap = 1000`은 추론이 조금만 길어져도 `content`가 비어 예외가 날 위험이 있다.
- **필요 변경**: `reasoning_effort: "low"` 적용과 함께, 번역/추천 메서드의 `maxTokenCap`을 추론 모델 기준으로 상향(예: 단문 추천 `2048`, 문단/다중 줄 번역 `4096`)하거나 공급자별 최소 토큰 바닥값을 고려해야 한다.
- 응답 본문 파싱(`OpenAiResponseBody.ReadTextAsync` / `ReadDeltasAsync`)은 `message.content` / `delta.content`만 읽으므로 K-EXAONE의 `reasoning_content` 필드는 자연스럽게 무시되어 번역문에 섞이지 않는다. 혹시 `<think>` 태그가 본문에 섞이는 경우에도 기존 `StripReasoning`·`ReasoningFilter`가 제거한다.

#### (4) Rate Limit 헤더 및 오류 판별 확장

- 대상 파일: `microservices/AIAgentServer/Services/LLMService.cs` (`RecordUsage`, `LogRemainingQuota`, `ReadRetryAfterSeconds`, `LooksAccountWideLimit`)
- **현행 문제**:
  - `RecordUsage`가 `x-ratelimit-limit-requests`, `x-ratelimit-remaining-requests`만 읽어 K-EXAONE의 `x-day-rate-limit`, `x-day-rate-limit-remaining` 등이 `/admin/status/server`에 표시되지 않는다.
  - `ReadRetryAfterSeconds`가 `retry-after-ms`를 읽지 못한다.
- **필요 변경**:
  - `x-ratelimit-limit-requests`가 없을 때 `x-day-rate-limit`(또는 `x-minute-rate-limit`)로 폴백 읽기
  - `x-ratelimit-remaining-requests`가 없을 때 `x-day-rate-limit-remaining`으로 폴백 읽기
  - `retry-after-ms` 밀리초 헤더를 초 단위로 올림 환산
  - `429` 발생 시 `x-day-rate-limit-remaining == "0"`이면 `isAccountWideLimit: true`로 판정해 즉시 안내/전환

#### (5) 일반 영문 번역 전용 엔드포인트·프롬프트 분리 (⚠️ 기존 `POST /api/ai/translate` 재사용 금지)

- 대상 파일:
  - `microservices/AIAgentServer/Services/AiFeature.cs`
  - `microservices/AIAgentServer/Services/LLMService.cs`
  - `microservices/AIAgentServer/Endpoints/AIEndpoints.cs`
- **현행 문제**:
  - 기존 `POST /api/ai/translate` (`LLMService.TranslateAsync`)는 「AI 작업」 로그 탭(`LogTranslateView`) 전용으로, 시스템 프롬프트에 **"개발 로그를 옮기는 번역기"**, **대괄호 `[]`·밑줄 `_` 강제 분할 번역 규칙**이 들어 있다.
  - 게다가 `web/tests/JSini.Web.Architecture.Tests/LogTranslatePromptTests.cs`가 이 프롬프트 문구를 아키텍처 테스트로 고정 검증하고 있다.
  - 따라서 기존 프롬프트를 고치면 아키텍처 테스트가 깨지고, 그대로 쓰면 일반 UI/문서 영문 번역 품질이 망가진다.
- **필요 변경**:
  - 기존 `POST /api/ai/translate` (`AiFeature.Translate`)는 로그 번역용으로 그대로 보존한다.
  - 일반 영문 번역 전용 엔드포인트(예: `POST /api/ai/translate/text` 또는 `POST /api/ai/translate/en`)와 기능 상수(`AiFeature.TranslateEn = "translate-en"` 등)를 신설한다.
  - 영문 번역 전용 시스템 프롬프트에는 다음 요소를 반영한다:
    1. **출력 형식 고정**: 설명·인사말·따옴표·마크다운 없이 번역 결과만 출력 (프롬프트 인젝션 방어 문구 포함)
    2. **도메인 용어집(Glossary) 주입**: 장례식장·포털 고유 용어의 영문 표기 일관성 확보 (예: 빈소 → `Mortuary Room` / `Visitation Room`, 발인 → `Funeral Procession`, 입관 → `Casketing`, 상주 → `Chief Mourner`, 영정사진 → `Memorial Portrait` 등 사내 표준 확정 후 주입)
    3. **HTML/플레이스홀더 보존 규칙**: `{0}`, `{{name}}`, HTML 태그, URL, 숫자는 변경하지 않고 텍스트만 번역

#### (6) 중복 번역 캐싱 및 배치 처리 (한도·속도·비용 최적화)

- 같은 UI 라벨·공지·안내 문구가 반복 번역되지 않도록 `(sourceHash, sourceLang, targetLang, domain)` 기준 캐시 계층 도입을 권장한다.
  - 1차(경량): `AIAgentServer`의 `IMemoryCache` (이미 `Program.cs`에 등록됨)
  - 2차(영구): 운영 번역량이 커지면 PostgreSQL 캐시 테이블(`scom.ai_translation_cache` 등) 검토
- 다건 번역(예: `scom.i18n_resources` 미번역 영문 일괄 생성)은 1건당 1회 호출 대신 JSON 배열 또는 번호 구분 배치(1회 20~50건)로 묶어 호출하면 일일 한도와 추론 오버헤드를 크게 줄일 수 있다.

---

### 3.3 API Gateway · 프론트엔드(`web/`) · 법무/정책 영향 사항

#### (1) API Gateway (`ApiGateway/appsettings.json`)
- `/api/ai/{**catch-all}` 경로가 이미 `ai-cluster` (`ActivityTimeout: 00:05:00`)로 매핑되어 있으므로, `AIAgentServer`에 신규 번역 경로를 추가해도 **게이트웨이 설정 변경은 불필요**하다.
- 단, **`AIAgentServer`는 `X-User-Id` 헤더가 없으면 무조건 `401`로 차단**(`Program.cs:224-236`)한다.
  - 따라서 비로그인 공개 사이트인 **회사 소개 사이트(`JSini.PublicSite` :5556 / `SiteServer` :5480)에서 방문자 요청마다 실시간으로 K-EXAONE을 호출하는 구조는 금지**해야 한다(인증 구조 위반 + 봇 트래픽으로 API 한도/비용 폭주 위험).
  - 소개 사이트나 대외 영문 화면은 **업무 포털 관리자가 작성/수정 시점에 번역 API를 호출해 DB(`scom.i18n_resources` 또는 영문 컬럼)에 저장하고, 공개 사이트는 저장된 영문을 서빙**하는 정적/사전 번역 패턴이 정석이다.

#### (2) 업무 포털 프론트엔드 (`web/`)
- **상태·대시보드 화면 (자동 반영)**:
  - `/admin/status/server` (`ServerStatus.razor`), `/projmng/ai/dashboard` (`AiDashboard.razor`)는 `GET /api/ai/providers`를 동적으로 그리므로 설정만 추가되면 카드/행 및 「정밀 확인」 버튼이 자동 노출된다.
- **AI 사용량 화면 (수동 라벨 추가 필요)**:
  - 신규 `AiFeature` 상수(예: `translate-en`)를 추가하면 아래 두 파일의 `FeatureOptions`에 동일한 키와 한글 이름을 반드시 추가해야 조회 필터가 정상 동작한다:
    - `web/src/Apps/JSini.Web.Admin/Components/Pages/AiUsageList.razor.cs`
    - `web/src/Apps/JSini.Web.Admin/Components/Pages/AiUsageDetailPage.razor.cs`
- **다국어 관리(`I18nList.razor`) 및 공통코드 연계**:
  - `AIAgentServer`에 `GET /api/ai/suggest-i18n`이 이미 구현되어 있으나, 현재 `AdminClient.cs`와 `I18nList.razor`에는 연동되어 있지 않다(`AdminClient.cs`는 `ai/suggest-code`만 연결).
  - `AdminClient`에 번역 호출 메서드를 추가하고 `I18nList`·`MenuList`·각 업무 등록 팝업(공지/안내문 등)에 「AI 영문 번역」 버튼을 배치하면 즉시 활용 가능하다.
- **프론트엔드 아키텍처 테스트**:
  - `web/` 변경 후 `dotnet test`(아키텍처 테스트) 통과 확인 필수 (`CLAUDE.md` 규칙).

#### (3) 개인정보처리방침 갱신 (`Privacy.razor`)
- 현재 회사 소개 사이트의 개인정보처리방침(`web/src/Site/JSini.PublicSite/Components/Pages/Privacy.razor` 국문 125행 · 영문 251행)에 외부 AI 서비스 사업자가 `Groq, OpenRouter, Google, Anthropic 등`으로 명시되어 있다.
- K-EXAONE API를 실서비스에 연동할 경우:
  - 공식 API(국내) 사용 시: 수탁자/제공 사업자 항목에 **LG AI연구원(대한민국)** 반영 검토 (국외 이전이 아닌 국내 처리 여부 확인)
  - FriendliAI 등 해외 리전 추론 파트너 사용 시: **국외 이전 항목**에 해당 사업자 및 리전 국가 추가 필수

---

### 3.4 비밀키 관리 · 배포 · 운영(DevOps) · DB 영향 사항

#### (1) 비밀키 관리 및 배포 절차 (저장소 커밋 금지)
- **개발 PC**: `microservices/AIAgentServer/appsettings.Local.json`에 `AI:Providers:kexaone:ApiKey` 등록
- **운영 서버**: `/srv/jsini/config/AIAgentServer/appsettings.Local.json`에 별도 키 등록 (`docker-compose.prod.yml`이 `/app/appsettings.Local.json:ro`로 마운트)
- **템플릿 갱신**: `scripts/secrets.env.example`에 `AI__Providers__kexaone__ApiKey=` 항목 주석 추가
- **반영**: `AiProviderRegistry`가 싱글턴으로 기동 시 1회 설정을 읽으므로 키 등록·변경 후 `ai` 컨테이너 재기동 필요 (`docker compose up -d --force-recreate ai` 또는 운영 제어판 `admin.jsini.co.kr`)
- **검증**: 포털 `/admin/status/server`의 AI 공급자 블록에서 `configured: true` 확인 및 「정밀 확인」 실행

#### (2) 30일 API 키 만료 대응 운영 체계 (공식 API 사용 시 필수)
- 현행 `LLMService.SendOnceAsync`는 `401 Unauthorized`를 **설정 오류로 판단해 자동 페일오버하지 않는다**(의도된 설계: 키 오류를 숨기지 않기 위함).
- 따라서 공식 무료 API의 30일 키가 만료되는 순간 **영문 번역 기능이 즉시 중단**된다.
- 대응 방안:
  1. 키 발급 시 발급일+23일/27일 기준 갱신 리마인더(또는 운영 배치/스케줄 점검) 등록
  2. `AIAgentServer`에서 K-EXAONE `401` 감지 시 `NotificationServer`를 통해 슈퍼관리자(`SYSTEM_ADMINISTRATOR`)에게 PWA 푸시/메일 경보 발송 검토
  3. **근본 해결**: 상용 서비스에서는 30일 만료가 없는 상용 계약 키 또는 FriendliAI 등 유료 파트너 API로 전환

#### (3) 네트워크 및 헬스체크
- 운영 서버의 `funeralv2-ai` 컨테이너에서 `https://api.exaone.ai:443` (또는 파트너 API 도메인) 아웃바운드 HTTPS 통신 허용 확인.
- `LlmHealthCheck`는 `AI:DefaultProvider`(`jsini`)만 주기 점검하므로 `kexaone`을 보조/번역 전용 공급자로 두면 기존 `/health` 자동 점검에서 K-EXAONE 일일 한도를 깎지 않는다. 상태 확인은 관리자가 누르는 「정밀 확인」(`POST /api/ai/health/deep?provider=kexaone`)을 사용한다.

#### (4) DB 영향도
- **사용량 기록 (`scom.ai_usage_logs`)**: `deploy/sql/ai-usage-2026-10-08.sql` 기준 `feature`, `provider_key`, `model`, `fail_reason` 모두 `text` 컬럼이므로 **별도 DB 마이그레이션 없이 즉시 기록·집계 가능**.
- **번역 결과 저장**: 다국어 UI 문구는 기존 `scom.i18n_resources` 테이블(`locale = 'en'`)을 그대로 사용 가능하다. 향후 장례식장/포털 특정 도메인 테이블(예: 고인 안내문, 공지, 소개 콘텐츠)에 영문 컬럼 또는 번역 캐시 테이블을 추가할 경우 `deploy/sql/` 스크립트 작성 및 운영 DB 선반영 절차를 따른다.

---

## 4. 권장 도입 로드맵 및 의사결정 체크리스트

### Phase 0. 도입 전 필수 의사결정 (착수 전 확정)
- [ ] **적용 범위 확정**: 사내 관리 보조(i18n·공통코드·내부 문서)인가, 고객/외부 노출 상용 서비스 영문 번역인가?
- [ ] **공급 경로 확정**:
  - PoC/비상용 보조 → LG AI연구원 공식 API (`api.exaone.ai`, 무료, 30일 키 만료·약관 준수)
  - 상용 서비스 운영 → LG AI연구원 상용 계약 문의 **또는** Apache 2.0 기반 상용 추론 파트너(FriendliAI 등) 채택
- [ ] **민감 정보 기준 확정**: 외부 API로 전송 금지할 필드(고인/상주 개인정보 등) 및 마스킹 정책 수립
- [ ] **장례·포털 영문 용어집(Glossary) 1차 목록 작성**

### Phase 1. PoC 연동 및 품질·속도 실측 (최소 변경)
- [ ] `microservices/AIAgentServer/appsettings.json`에 `kexaone` 공급자 추가 (`Effort: "low"`, `MaxTokens: 4096`, `AllowAutoFailover: false`)
- [ ] `OpenAIRequest.reasoning_effort` 직렬화 지원 및 K-EXAONE Rate Limit 헤더(`x-day-rate-limit*`, `retry-after-ms`) 파싱 보강
- [ ] 개발/운영 `appsettings.Local.json`에 API 키 배치 및 `scripts/secrets.env.example` 갱신
- [ ] `/admin/status/server` 「정밀 확인」 및 실제 한→영 번역 샘플(UI 라벨·장례 안내문·긴 문단) 품질·응답시간(`low` vs `high`) 실측

### Phase 2. MSA 영문 번역 기능 구축
- [ ] 일반 영문 번역 전용 엔드포인트(`POST /api/ai/translate/text`) 및 `AiFeature.TranslateEn` 추가 (기존 로그 번역 `/api/ai/translate`와 분리)
- [ ] 도메인 용어집(Glossary) 프롬프트 + 중복 번역 캐싱(`IMemoryCache` / DB) 적용
- [ ] `AdminClient` 및 `I18nList.razor` 등 포털 화면에 「AI 영문 번역」 버튼 및 일괄 번역 기능 연결
- [ ] `AiUsageList.razor.cs` · `AiUsageDetailPage.razor.cs`에 신규 `FeatureOptions` 추가 및 `dotnet test` 검증

### Phase 3. 운영 안정화 및 컴플라이언스
- [ ] (공식 API 유지 시) 30일 키 만료 예고·교체 절차 및 `401` 경보 알림 구축
- [ ] `web/src/Site/JSini.PublicSite/Components/Pages/Privacy.razor` (국문/영문) AI 사업자 고지 업데이트
- [ ] `/admin/status/ai-usage`에서 번역 호출량·실패율·평균 지연시간 모니터링 정착
