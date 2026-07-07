# DLsite Information Getter
## 概要
DLsiteのURL or 作品IDを元に、作品名、サークル名、作品種別等を取得するDLLです。

FANZA同人（`d_123456`形式）にも対応しています（`FanzaInfo`クラス）。

FANZAページの解析に[AngleSharp](https://github.com/AngleSharp/AngleSharp)を使用していますので、nugetで取得してください。

.NET Framework 4.8.1で開発しました。

## ※Ver.1.2から使い方が変わっています！

## Ver.1.7の変更点
- 取得項目を大幅に追加しました（かな表記・サークルID・年齢区分・作品カテゴリ・ファイル形式/容量・ページ数・シリーズ・紹介文・サンプル画像・音楽/作者/その他クリエイター・ジャンル詳細）。プロパティ一覧は下記の表を参照
- `product.json`のパース拡張のため、**キャッシュサーバ経由でもDLsite直接取得（フォールバック時）でも同じ項目が取得できます**

## Ver.1.6の変更点
- 自前キャッシュサーバ連携を追加しました。**DLLと同じフォルダに `DLsiteInfoGetter.cache.json` がある場合のみ有効**で、無ければ従来通り直接取得します（下記「キャッシュサーバ設定」参照）

## Ver.1.5の変更点
- 作品形式（`WorkType`/`WorkTypeString`）プロパティを追加しました（例：`SOU`/`ボイス・ASMR`、`MOV`/`動画`）。FANZA同人はページのカテゴリ名（`ボイス`、`コミック`等）を返します
- サイトID（`SiteId`）とAI生成作品判定（`IsAiGenerated`）を追加しました（v1.5.1）
- FANZA同人の英字レーベル入りcid（`d_aisoft3356`等）に対応しました
- 一時的な通信障害（503等）を「作品が存在しない」と区別できるようになりました。404のみ`ArgumentException`、それ以外の`WebException`はそのまま伝播します（v1.5.2）

## Ver.1.4の変更点
- DLsiteの情報取得をHTMLスクレイピングから公式JSON API（`product.json`）に移行しました。これによりAI生成作品（aix）などの新レイアウト作品でも取得できます
- FANZA同人対応の`FanzaInfo`クラスを追加しました（使い方は下記参照）


## 依存関係（単体DLLで動く？）
- **DLsite機能（`DLsiteInfo`）だけなら `DLsiteInfoGetter.dll` 単体で動きます**（.NET標準ライブラリのみ使用）
- **FANZA機能（`FanzaInfo`）を使う場合は同梱のAngleSharp一式が必要です**（AngleSharp.dll / System.Buffers / System.Memory / System.Numerics.Vectors / System.Runtime.CompilerServices.Unsafe / System.Text.Encoding.CodePages）。リリースzipには全部入っています

.NET Framework 4.8.1ビルドですが、.NET 8アプリからの参照でも動作します（DLGameManager / DLVoiceLibrary / DLFolderSorterで使用中）。


## 使い方
	using DLsiteInfoGetter;
 
	string searchTarget = "RJ162718";  // "https://www.dlsite.com/maniax/work/=/product_id/RJ162718.html" などでも可
	DLsiteInfo result = DLsiteInfo.GetInfo(searchTarget);


| I/O | パラメータ | 型 | 概要 |
|-----|-------------|----|----|
|  I  | searchTarget | string | 検索を行う作品IDもしくはURL |
|  O  | result | DLsiteInfo | 返却値（プロパティは下記を参照） |
|  -  | result.ProductId | string | 作品ID |
|  -  | result.Title | string | 作品名称 |
|  -  | result.Circle | string | サークル名 |
|  -  | result.ProductType | string | 作品種別（RJ、VJなど） |
|  -  | result.WorkType | string | 作品形式のコード（SOU=ボイス・ASMR、MOV=動画、RPG=ロールプレイングなど） |
|  -  | result.WorkTypeString | string | 作品形式の表示名（「ボイス・ASMR」「動画」など） |
|  -  | result.SiteId | string | 作品が属するサイト（maniax=同人、pro=商業、aix=AI生成作品） |
|  -  | result.IsAiGenerated | bool | AI生成作品かどうか |
|  -  | result.ImageUrl | string | 作品のサムネ画像URL |
|  -  | result.SellDate | DateTime | 作品の販売日 |
|  -  | result.HasSellDate | bool | 販売日が取得できたかどうか（falseの場合SellDateには現在日時が入る） |
|  -  | result.ScenarioWriter | string[] | シナリオ |
|  -  | result.Illustrator | string[] | イラスト |
|  -  | result.VoiceActor | string[] | 声優 |
|  -  | result.Genre | string[] | ジャンル |

Ver.1.7で追加されたプロパティ（未取得時はstring=空文字、配列=空配列、数値=0、`PageNumber`=null）：

| I/O | パラメータ | 型 | 概要 |
|-----|-------------|----|----|
|  -  | result.WorkNameKana | string | 作品名のかな表記（五十音ソートに使える） |
|  -  | result.MakerId | string | サークル・メーカーのID（例：`RG01067106`）。名前の表記ゆれに依存しないグルーピング用 |
|  -  | result.WorkCategory | string | 作品カテゴリ（`doujin`=同人、`com`=商業など） |
|  -  | result.AgeCategory | int | 年齢区分のコード（1=全年齢、2=R-15、3=18禁） |
|  -  | result.AgeCategoryString | string | 年齢区分の文字列（`all` / `r15` / `adult`） |
|  -  | result.SexCategory | int | 対象性別コード（product.jsonの生値。値の意味は非公開のため参考情報） |
|  -  | result.IsBl | bool | BL作品フラグ（product.jsonの生値） |
|  -  | result.IsTl | bool | TL作品フラグ（※実データ上は男性向け作品でもtrueが返ることが多く、判別には使えない可能性あり） |
|  -  | result.FileTypeString | string | ファイル形式の表示名（「WAV」「APK」「JPEG」など） |
|  -  | result.ContentsFileSize | long | 作品ファイルの合計サイズ（バイト） |
|  -  | result.PageNumber | int? | ページ数（漫画・CG集など。概念がない作品はnull） |
|  -  | result.SeriesId | string | シリーズID（シリーズに属さない作品は空文字） |
|  -  | result.SeriesName | string | シリーズ名 |
|  -  | result.IntroS | string | 短い紹介文 |
|  -  | result.ImageSamples | string[] | サンプル画像のURL（表示順・https補完済み） |
|  -  | result.MusicComposer | string[] | 音楽 |
|  -  | result.Author | string[] | 作者 |
|  -  | result.OtherCreators | string[] | その他のクリエイター |
|  -  | result.GenreDetails | DLsiteGenre[] | ジャンル詳細（`Id`=ジャンルID / `Name`=名前 / `SearchVal`=検索用値）。名前だけでよければ`Genre`を使う |


## 使い方（FANZA同人）
	using DLsiteInfoGetter;

	string searchTarget = "d_750863";  // "https://www.dmm.co.jp/dc/doujin/-/detail/=/cid=d_750863/" などでも可
	FanzaInfo result = FanzaInfo.GetInfo(searchTarget);

返却値のプロパティは`DLsiteInfo`とほぼ共通です。相違点：
- `SellDate`は配信開始日、`ProductType`は`d_`固定
- `WorkType`はページのカテゴリ名（`ボイス`/`コミック`/`CG`/`ゲーム`）、`SiteId`はありません
- `IsAiGenerated`は作品形式アイコンの「・AI」表記（例：`コミック・AI`）で判定します



## キャッシュサーバ設定（Ver.1.6+・任意）

DLLと同じフォルダに `DLsiteInfoGetter.cache.json` を置くと、DLsite/FANZAへの直接アクセスの前にキャッシュサーバを参照するようになります。**ファイルが無ければ従来通りの動作**（直接取得のみ）です。

	{
	  "cacheServerUrl": "https://dlinfo.fanet.work",
	  "timeoutMs": 3000,
	  "apiKey": "（任意）"
	}

| キー | 必須 | 概要 |
|------|------|------|
| cacheServerUrl | 必須 | キャッシュサーバのベースURL |
| timeoutMs | 任意 | キャッシュサーバへのタイムアウト（既定3000ms） |
| apiKey | 任意 | FANZA情報の書き戻し用キー（サーバの`/keys`ページで発行）。省略時は参照のみ |

動作の詳細：
- `DLsiteInfo.GetInfo()`はキャッシュサーバを優先参照し、タイムアウト・接続不可・サーバ障害時は自動でDLsite直接取得にフォールバックします（アプリ側の対応は不要）
- `FanzaInfo.GetInfo()`はキャッシュにあればスクレイプせずに返し、無ければFANZAをスクレイプして結果をサーバへ書き戻します（`apiKey`設定時のみ。書き戻し失敗は呼び出し元に影響しません）
- キャッシュサーバはDLsiteと同じ`product.json`形式を返すため、取得できる項目はどちらの経路でも同一です

## 実装例（C#であればtry-catchで例外を検知できる…らしい。）
	private void SearchButton_Click(object sender, EventArgs e)
	{
		SearchResultText.Text = string.Empty;
		resultText = string.Empty;
		resultImagePath = string.Empty;

		if (!string.IsNullOrEmpty(SearchTargetText.Text.Trim()))
		{
			try
			{
				DLsiteInfo result = DLsiteInfo.GetInfo(SearchTargetText.Text.Trim());
				resultText = result.Title;
				SearchResultText.Text = result.Title;
				ImageText.Text = result.ImageUrl;
				ImageBox.ImageLocation = result.ImageUrl;
			}
			catch (Exception ex)
			{
				ImageBox.ImageLocation = null;
				MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
			SaveButton.Focus();
		}
		else
		{
			SearchTargetText.Focus();
		}
	}

 
![image](https://github.com/dekotan24/DLsiteInfoGetter/assets/27037519/47761f44-78d6-45e5-8b2d-fef498ab74f2)

![image](https://github.com/dekotan24/DLsiteInfoGetter/assets/27037519/4720e3ff-fad5-44da-a963-6d2bc3a8b136)

