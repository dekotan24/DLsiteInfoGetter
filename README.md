# DLsite Information Getter
## 概要
DLsiteのURL or 作品IDを元に、作品名、サークル名、作品種別等を取得するDLLです。

FANZA同人（`d_123456`形式）にも対応しています（`FanzaInfo`クラス）。

FANZAページの解析に[AngleSharp](https://github.com/AngleSharp/AngleSharp)を使用していますので、nugetで取得してください。

.NET Framework 4.8.1で開発しました。

## ※Ver.1.2から使い方が変わっています！

## Ver.1.4の変更点
- DLsiteの情報取得をHTMLスクレイピングから公式JSON API（`product.json`）に移行しました。これによりAI生成作品（aix）などの新レイアウト作品でも取得できます
- FANZA同人対応の`FanzaInfo`クラスを追加しました（使い方は下記参照）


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

返却値のプロパティは`DLsiteInfo`と共通です（`SellDate`は配信開始日、`ProductType`は`d_`固定）。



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

