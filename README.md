# DLsite Information Getter
## 概要
DLsiteのURL or 作品IDを元に、作品名、サークル名、作品種別等を取得するDLLです。

FANZA同人（`d_123456`形式）にも対応しています（`FanzaInfo`クラス）。

FANZAページの解析に[AngleSharp](https://github.com/AngleSharp/AngleSharp)を使用していますので、nugetで取得してください。

.NET Framework 4.8.1で開発しました。

## ※Ver.1.2から使い方が変わっています！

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


## 使い方（FANZA同人）
	using DLsiteInfoGetter;

	string searchTarget = "d_750863";  // "https://www.dmm.co.jp/dc/doujin/-/detail/=/cid=d_750863/" などでも可
	FanzaInfo result = FanzaInfo.GetInfo(searchTarget);

返却値のプロパティは`DLsiteInfo`とほぼ共通です。相違点：
- `SellDate`は配信開始日、`ProductType`は`d_`固定
- `WorkType`はページのカテゴリ名（`ボイス`/`コミック`/`CG`/`ゲーム`）、`SiteId`はありません
- `IsAiGenerated`は作品形式アイコンの「・AI」表記（例：`コミック・AI`）で判定します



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

