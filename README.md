# GripOn

(옛 이름: ControlNow · Formerly ControlNow)

**게임 컨트롤러로 PC 전체를 조작**합니다. 스틱은 마우스 · 스크롤, 버튼은 클릭 · 단축키 · 매크로 · 볼륨 · 밝기, 그리고 Rewynd 리플레이 저장과 TapDeck 덱 버튼까지.

🌐 https://kgy9948.github.io/GripOn/ · ⬇ [릴리스](https://github.com/kgy9948/GripOn/releases/latest)

## 기능
- Xbox 컨트롤러(XInput · 가이드 버튼 포함). DualSense · 스위치 프로는 Steam Input · DS4Windows 로 XInput 처럼 연결
- 스틱: 마우스(빠르기 · 가속 곡선 · 데드존) · 스크롤(휠 한 칸 단위 — 대부분의 앱에서 동작) · 방향키 · 없음
- 버튼 17개마다 동작: 마우스 버튼 · 키/단축키(꾹 누르면 반복) · 글자 입력 · 매크로 · 미디어/볼륨 · 화면 밝기(노트북) · Windows(화상 키보드 · 작업 보기 · 바탕 화면 · 잠금 · 모니터 끄기 · 캡처 …) · 프로그램 실행 · Rewynd · TapDeck
- 앱별 프로필: 맨 앞 프로그램에 따라 버튼 배치 자동 전환 · 꾹 누르기 동작 · 정밀 모드(누르는 동안 커서 느리게) · 배터리 부족 알림
- 실험실(기본 꺼짐): 커서 부드럽게 · 오른쪽 스틱 튕기기 제스처 · 누를 때 진동 · 화면 끝 넘기기 · 빠른 입력 읽기 · 진동 신호 · 스틱 재기
- 실험실 › 시스템 튜닝(기본 꺼짐, 켤 때 경고 · 원래 값 백업 · 끄면 정확히 되돌림): 가이드 버튼이 Xbox Game Bar 를 열지 않게 · Windows 포인터 가속 끄기 · USB 선택적 절전 끄기. '설정 › 실험실 › 모두 되돌리기' 또는 `gripon labs restore`
- **입력 되감기**: 방금 컨트롤러로 한 조작(최근 60초)을 나중에 매크로로 · 버튼 하나로 다시 하기. GripOn 이 보낸 입력만 메모리에 적고 파일로 남기지 않음
- **상황 층**: 버튼을 누르고 있는 동안 · 글자를 입력하는 중 · 전체 화면일 때 다른 배치와 스틱 역할
- **배치 연습**: 내 배치를 문제로 내고, 틀린 것을 더 자주
- 연타 · 눌러 두기 · 누르는 동안 배치 보기 · 배치 파일(.gripon) 내보내기 · 가져오기(프로그램 실행은 가져오지 않음)
- 연결이 끊기거나 화면이 잠기거나 강제로 끝나도 누르던 버튼 · 키를 모두 뗌
- 매크로: `key ctrl+c` · `key right x5` · `down shift` · `up shift` · `text 안녕` · `wait 200` · `click left` · `press left` · `release left` · `move 100 0` · `wheel -120`
- Rewynd 연동: 리플레이 저장 · 최근 30초 · 버퍼 켜기/끄기 (Rewynd 로컬 API)
- TapDeck 연동: 폰처럼 PIN 으로 연결해 덱 버튼을 컨트롤러 버튼으로
- 가이드 버튼 · Back + Start 1초로 켜기 · 끄기(진동), 전체 화면 게임이 앞에 있으면 자동 멈춤 (게임에는 컨트롤러가 그대로)
- 처음 설정 마법사: 처음 켤 때 모양 · 시작 · 조작 · 연동 · 실험실 · 끝 6단계 (모두 건너뛸 수 있음, '설정 › 처음 설정 다시'로 다시 열기). 마우스 · 키보드 · 컨트롤러로 조작
- 알림 영역 · 로그인할 때 시작 · CLI · 심플 다크/라이트(자동) · 한국어/English · 자체 자동 업데이트 · 버그 리포트 · 문의 · 후원

## CLI
```
gripon status                 # 연결된 컨트롤러 · 배터리
gripon bindings               # 버튼 배치
gripon bind Y key:ctrl+z
gripon bind RB renow:save
gripon run media:mute         # 동작을 지금 한 번
gripon profiles               # 앱별 프로필
gripon release                # 누르고 있는 것을 모두 떼고 매크로 멈추기
gripon layers                 # 상황 층
gripon export my.gripon       # 배치를 파일로 (--typing: 매크로 · 글자 입력도)
gripon import my.gripon       # 새 프로필로 가져오기 (--check: 내용만 보기)
gripon labs [restore]         # 실험 기능 상태 · 모두 끄고 바꾼 Windows 설정 되돌리기
```

## 앱 성격
| 항목 | GripOn |
|---|---|
| 관리자 권한 | X (선택: 관리자 창도 조작하려면 '관리자 권한으로 다시 시작') |
| 자동 실행 | O (선택 · 알림 영역) |
| NowDock 실행 · 관리 · 업데이트 | O |
| 자체 자동 업데이트 | O |
| CLI | O |

## 빌드
`dotnet build GripOn.csproj -c Release` (.NET Framework 4.8). 엔진 시험: `GripOn.exe selftest` (컨트롤러 없이 정해 둔 입력으로 확인).

## English
GripOn turns a game controller into a full PC controller: stick mouse and scrolling, clicks, shortcuts, macros, volume and brightness, plus Rewynd replay saves and TapDeck deck buttons. A first-run setup wizard (look, startup, controls, integrations, Labs; skippable, reopen from Settings) works with mouse, keyboard or the controller itself. Toggle with the Guide button or Back + Start; it pauses automatically while a full-screen game is in front. Input rewind turns what you did in the last 60 seconds into a macro, layers change the layout while you hold a button, type or watch full screen, and layout practice quizzes you on your own buttons. Whatever happens (disconnect, lock screen, forced exit), held buttons and keys are released. Themes: Auto, Simple light/dark, Light Plus / Dark Plus with palettes you can make and share, and Claude Edition light/dark with its own layout.

MIT License.
