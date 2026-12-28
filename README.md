# Photo Timeline

사진을 찍은 순서대로 늘어놓고, 어디에서 찍었는지 지도로 보여 주는 Windows 프로그램입니다.

![사진 목록과 지도](docs/screenshot.png)

<sub>예시 사진은 직접 만든 그림이고, 위치는 서울 도심의 임의 좌표입니다.</sub>

## 이런 일을 할 수 있습니다

- 여행 사진을 찍은 순서대로 보고, 다닌 길을 지도에서 확인하기
- 여러 카메라와 휴대폰으로 찍은 사진을 시간순으로 모으기
- 찍은 순서대로 파일 이름을 붙여 다른 폴더에 복사하기

## 설치하기

1. [다운로드 페이지](https://github.com/rjawjd202/PhotoTimeline/releases/latest)를 엽니다.
2. 아래쪽 **Assets**에서 이름이 `win-x64.zip`으로 끝나는 파일을 눌러 받습니다. `Source code`는 실행 파일이 아니니 받지 않아도 됩니다.
3. 받은 파일을 마우스 오른쪽 버튼으로 누르고 **압축 풀기**를 고릅니다.
4. 풀린 폴더에서 **PhotoTimeline**을 두 번 누르면 실행됩니다.

64비트 Windows 10과 11에서 쓸 수 있습니다. 지우고 싶을 때는 폴더를 삭제하면 됩니다.

<details>
<summary><b>"Windows의 PC 보호" 창이 나와요</b></summary>

아직 널리 알려지지 않은 새 프로그램이라 Windows가 한 번 확인하는 것입니다. 위 다운로드 페이지에서 받은 파일이라면 **추가 정보**를 누른 뒤 **실행**을 누르세요.

</details>

## 사용하기

1. 사진 파일을 왼쪽 목록에 끌어 놓거나 **사진 추가**를 누릅니다.
2. 지도를 보려면 **지도 켜기**를 누릅니다. 목록에서 사진을 누르면 찍은 곳을 확대해서 보여 줍니다. 위아래 화살표 키로 넘기면 지금 배율 그대로 따라갑니다.
3. 정리한 사진을 저장하려면 **내보내기**를 누릅니다.
   - **폴더로 복사**: 원본은 그대로 두고, 순서대로 이름을 붙인 사본을 만듭니다. 보통은 이것을 쓰세요.
   - **원본 이름 변경**: 원본 파일의 이름을 직접 바꿉니다. 프로그램에서 되돌릴 수 없습니다.

## 자주 묻는 질문

<details>
<summary><b>내 사진이 인터넷에 올라가나요?</b></summary>

아니요. 사진 파일은 이 PC 밖으로 보내지 않습니다. 다만 지도를 켜면 지도 그림을 OpenStreetMap에서 받아 오기 때문에, 그 서버가 내 IP 주소와 사진을 찍은 곳 주변을 알 수 있습니다. 그래서 지도는 처음에 꺼져 있고, 언제든 **지도 끄기**로 끌 수 있습니다.

</details>

<details>
<summary><b>"GPS 없음"이라고 나와요.</b></summary>

사진 파일에 위치가 들어 있지 않은 것입니다. 카메라의 위치 기능을 끄고 찍었거나, 메신저로 주고받은 사진은 위치가 빠져 있는 경우가 많습니다.

</details>

<details>
<summary><b>지도가 나오지 않아요.</b></summary>

인터넷에 연결되어 있는지 확인하세요. WebView2를 설치하라는 안내가 나오면 [Microsoft 페이지](https://developer.microsoft.com/microsoft-edge/webview2/)에서 받아 설치한 뒤 다시 실행하세요.

</details>

<details>
<summary><b>아이폰 사진(HEIC)의 미리보기가 나오지 않아요.</b></summary>

Windows에 HEIC를 여는 기능이 없으면 그럴 수 있습니다. Microsoft Store에서 "HEIF 이미지 확장"을 설치해 보세요.

</details>

<details>
<summary><b>문제를 알리고 싶어요.</b></summary>

[문제 알리기](https://github.com/rjawjd202/PhotoTimeline/issues)에 남겨 주세요. GitHub 계정이 필요합니다. 다른 사람도 볼 수 있으니 개인적인 사진이나 위치는 올리지 마세요.

</details>

## 소스 코드와 빌드

C# · WPF(.NET 10, Fluent 테마)로 만들었고, 지도는 WebView2 안에서 Leaflet으로 그립니다. 사진 정보는 MetadataExtractor로 읽습니다.

<details>
<summary><b>빌드하고 테스트하기</b></summary>

Windows와 .NET 10 SDK가 필요합니다.

```powershell
git clone https://github.com/rjawjd202/PhotoTimeline.git
cd PhotoTimeline
dotnet run --project .\PhotoTimeline.App.csproj
dotnet test .\tests\PhotoTimeline.Tests
```

</details>

<details>
<summary><b>배포용 ZIP 만들기</b></summary>

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Publish-Release.ps1
```

`artifacts` 폴더에 .NET 런타임을 포함한 `win-x64` ZIP과 SHA-256 파일이 생깁니다. 버전은 `PhotoTimeline.App.csproj`의 `Version`을 따릅니다.

</details>

<details>
<summary><b>받은 파일 검증하기 (SHA-256)</b></summary>

실행 파일에는 코드 서명이 없습니다. 아래 값이 릴리즈에 함께 올린 `.sha256` 파일의 값과 같은지 비교하세요.

```powershell
Get-FileHash .\PhotoTimeline-0.1.0-win-x64.zip -Algorithm SHA256
```

</details>

<details>
<summary><b>설정이 저장되는 곳</b></summary>

지도 설정과 WebView2 데이터는 `%LocalAppData%\PhotoTimeline`에 저장됩니다.

</details>

## 라이선스

[MIT](LICENSE) 라이선스입니다. 함께 쓰는 소프트웨어의 라이선스는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)에 있습니다. 
지도 데이터는 © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors입니다.
