# stardew-valley-mods

스타듀밸리 SMAPI 모드 모음입니다.

| 모드 | 설명 | 상태 |
|---|---|---|
| [Gift Delivery](GiftDelivery) | 우편함에서 주민에게 소포로 선물 보내기 | 개발 중 (0.3.1) |
| [Pelican Phone](PelicanPhone) | 할 일과 날씨와 생일을 알려주고, 주민과 메시지를 주고받고, 사진을 찍어 모으는 휴대폰 | 개발 중 (0.32.0) |
| [Pelican Phone - Village News](PelicanPhoneNews) | 휴대폰에 주민들의 소식 앱 더하기 | 개발 중 (0.10.0) |
| [Pelican Phone - Errands](PelicanPhoneErrands) | 휴대폰에 게시판 의뢰 앱 더하기 | 개발 중 (0.4.0) |
| [Pelican Phone - Season Recap](PelicanPhoneRecap) | 휴대폰에 계절마다 한 일을 돌아보고 친구와 나란히 보는 결산 앱 더하기 | 개발 중 (0.1.2) |
| [Shadows After Dark - Every Night](ShadowsEveryNight) | After Dark Series의 그림자가 매일 밤 나타나 따라다니게 하는 비공식 애드온 | 개발 중 (0.9.0) |

## 빌드

1. 스타듀밸리 1.6.14 이상과 [SMAPI](https://smapi.io) 4.1.10 이상을 설치합니다.
2. .NET SDK 6 이상을 설치합니다.
3. 저장소 폴더에서 `dotnet build`를 실행합니다.

게임 폴더는 자동으로 찾습니다. 빌드한 모드는 게임의 `Mods` 폴더에 설치되고, 배포용 zip은 `_releases`에 생깁니다.

## 버전 태그

모드마다 버전이 다르므로 `GiftDelivery/0.1.0`처럼 모드 이름을 붙입니다.

## 라이선스

[MIT](LICENSE). Pelican Phone에 들어 있는 글꼴 [Galmuri](https://github.com/quiple/galmuri)는 [SIL Open Font License](PelicanPhone/assets/fonts/LICENSE.txt)를 따릅니다.
