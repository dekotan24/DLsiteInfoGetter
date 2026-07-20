//
// FanzaInfo：FANZA同人から情報を取得するクラス
//
// 対応する作品ID形式：d_123456（FANZA同人のcid。d_aisoft3356 のような英字入りレーベル形式も存在する）
// 対応するURL形式：https://www.dmm.co.jp/dc/doujin/-/detail/=/cid=d_123456/
//
// ※年齢確認はage_check/=/declared=yes/エンドポイントを経由して回避する（サーバ発行のCookieをCookieContainerで受ける）
//   静的Cookie「age_check_done=1」の直付けは2026年7月頃から通用しなくなった（guest_id等のサーバ発行Cookieが必須になった）
//

using AngleSharp.Html.Parser;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace DLsiteInfoGetter
{
	public class FanzaInfo
	{
		#region プロパティ
		/// <summary>
		/// 作品ID
		/// </summary>
		public string ProductId { get; private set; }
		/// <summary>
		/// 作品名
		/// </summary>
		public string Title { get; private set; }
		/// <summary>
		/// サークル名
		/// </summary>
		public string Circle { get; private set; }
		/// <summary>
		/// 作品種別
		/// </summary>
		public string ProductType { get; private set; }
		/// <summary>
		/// 作品形式（パンくずリスト由来のカテゴリ名。例：「ボイス」「ゲーム」「CG・イラスト」。取得できない場合は空文字）
		/// </summary>
		public string WorkType { get; private set; }
		/// <summary>
		/// AI生成作品かどうか（作品形式アイコンが「コミック・AI」のように「・AI」付きで表示される作品）
		/// </summary>
		public bool IsAiGenerated { get; private set; }
		/// <summary>
		/// 作品画像のURL
		/// </summary>
		public string ImageUrl { get; private set; }
		/// <summary>
		/// 販売日（配信開始日）
		/// </summary>
		public DateTime SellDate { get; private set; }
		/// <summary>
		/// 販売日が取得できたかどうか（falseの場合、SellDateには現在日時が入っている）
		/// </summary>
		public bool HasSellDate { get; private set; }
		/// <summary>
		/// シナリオ
		/// </summary>
		public string[] ScenarioWriter { get; private set; }
		/// <summary>
		/// イラスト
		/// </summary>
		public string[] Illustrator { get; private set; }
		/// <summary>
		/// 声優
		/// </summary>
		public string[] VoiceActor { get; private set; }
		/// <summary>
		/// ジャンル
		/// </summary>
		public string[] Genre { get; private set; }
		#endregion

		#region メソッド
		/// <summary>
		/// 検索結果を返却します。
		/// </summary>
		/// <param name="productId">作品ID</param>
		/// <param name="title">作品名</param>
		/// <param name="circle">サークル名</param>
		/// <param name="productType">作品種別</param>
		/// <param name="imageUrl">作品画像のURL</param>
		/// <param name="sellDate">販売日</param>
		/// <param name="voiceActor">声優</param>
		/// <param name="genre">ジャンル</param>
		private FanzaInfo(string productId, string title, string circle, string productType, string workType, bool isAiGenerated, string imageUrl, DateTime sellDate, bool hasSellDate, string[] scenarioWriter, string[] illustrator, string[] voiceActor, string[] genre)
		{
			ProductId = productId;
			Title = title;
			Circle = circle;
			ProductType = productType;
			WorkType = workType;
			IsAiGenerated = isAiGenerated;
			ImageUrl = imageUrl;
			SellDate = sellDate;
			HasSellDate = hasSellDate;
			ScenarioWriter = scenarioWriter;
			Illustrator = illustrator;
			VoiceActor = voiceActor;
			Genre = genre;
		}

		/// <summary>
		/// 作品情報を取得する
		/// </summary>
		/// <param name="target">FANZAのURLもしくは作品ID（d_123456形式）</param>
		/// <returns>検索結果</returns>
		/// <exception cref="ArgumentException"></exception>
		public static FanzaInfo GetInfo(string target)
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			// 入力されたテキストを作品ID形式に整形する
			string productId = TextAnalyze(target);

			if (string.IsNullOrEmpty(productId))
			{
				throw new ArgumentException("入力されたテキストが作品ID形式ではありません。");
			}

			// キャッシュサーバの設定（DLL隣接のDLsiteInfoGetter.cache.json）がある場合は先にキャッシュを参照する
			FanzaInfo cached = TryGetFromCache(productId);
			if (cached != null)
			{
				return cached;
			}

			// 作品情報を取得するURLを構築する
			string url = "https://www.dmm.co.jp/dc/doujin/-/detail/=/cid=" + productId + "/";

			// 作品情報を取得する。年齢確認はdeclared=yesエンドポイント経由で回避する
			// （declared=yesが年齢確認Cookie（age_check_done/ckcy/guest_id）をSet-Cookieしつつrurlへ302するため、
			//   CookieContainer付きでリダイレクトを追跡すると1リクエストで作品ページに到達できる）
			string ageCheckUrl = "https://www.dmm.co.jp/age_check/=/declared=yes/?rurl=" + Uri.EscapeDataString(url);
			string html;
			try
			{
				HttpWebRequest request = (HttpWebRequest)WebRequest.Create(ageCheckUrl);
				request.CookieContainer = new CookieContainer();
				request.AllowAutoRedirect = true;
				request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
				using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
				using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
				{
					html = reader.ReadToEnd();
				}
			}
			catch (WebException ex)
			{
				// 404のみ「作品が存在しない」と確定できる。それ以外（503・タイムアウト・接続断等）は
				// 一時的な障害の可能性があるためWebExceptionのまま伝播させ、呼び出し側に再試行判断させる
				// （以前は全部ArgumentExceptionに丸めていたため、一時障害が恒久not found扱いされる問題があった）
				HttpWebResponse errorResponse = ex.Response as HttpWebResponse;
				if (errorResponse != null && errorResponse.StatusCode == HttpStatusCode.NotFound)
				{
					throw new ArgumentException("作品情報が見つかりませんでした。作品ID: " + productId, ex);
				}
				throw;
			}

			// HTMLから作品情報を抽出する
			var parser = new HtmlParser();
			var doc = parser.ParseDocument(html);

			// 年齢認証ページのまま返ってきた場合はFANZA側の仕様変更を疑う（作品不存在と誤判定しないよう専用の例外で伝える）
			if ((doc.Title ?? string.Empty).Contains("年齢認証"))
			{
				throw new InvalidOperationException("FANZAの年齢認証を通過できませんでした（回避方法が無効化された可能性があります）。作品ID: " + productId);
			}

			// サークル名
			var circleElement = doc.QuerySelector(".m-circleName a");
			string circle = circleElement != null ? circleElement.TextContent.Trim() : string.Empty;

			// 作品名（<title>タイトル(サークル名)｜FANZA同人</title> から抽出する）
			string title = doc.Title ?? string.Empty;
			int sepIndex = title.IndexOf("｜FANZA");
			if (sepIndex >= 0)
			{
				title = title.Substring(0, sepIndex);
			}
			title = title.Trim();
			// 末尾の「(サークル名)」を除去する
			if (circle.Length > 0 && title.EndsWith("(" + circle + ")"))
			{
				title = title.Substring(0, title.Length - circle.Length - 2).Trim();
			}

			// サムネ画像
			var imageElement = doc.QuerySelector("meta[property='og:image']");
			string imageUrl = imageElement != null ? (imageElement.GetAttribute("content") ?? string.Empty) : string.Empty;
			if (imageUrl.StartsWith("//"))
			{
				imageUrl = "https:" + imageUrl;
			}

			// 販売日（配信開始日。例：「2026/04/18 00:00」。取得できない場合は現在日時とし、HasSellDateをfalseにする）
			var sellDateElement = doc.QuerySelector("dt.informationList__ttl:contains('配信開始日') + dd");
			DateTime sellDate = DateTime.MinValue;
			bool hasSellDate = sellDateElement != null && DateTime.TryParse(sellDateElement.TextContent.Trim(), out sellDate);
			if (!hasSellDate)
			{
				sellDate = DateTime.Now;
			}

			// シナリオ・イラスト・声優・ジャンル（informationListのdt/dd構造から抽出する）
			string[] scenarioArray = ExtractRowNames(doc, "シナリオ");
			string[] illustArray = ExtractRowNames(doc, "イラスト");
			string[] voiceActor = ExtractRowNames(doc, "声優");
			string[] genreArray = ExtractRowNames(doc, "ジャンル");

			// 作品形式（パンくずリストのJSON-LDから抽出する）
			string workType = ExtractBreadcrumbWorkType(doc, circle);

			// AI生成作品の判定（作品属性アイコンが「コミック・AI」のように「・AI」付きになる）
			bool isAiGenerated = false;
			var attributeIcons = doc.QuerySelectorAll(".productAttribute-listItem span");
			foreach (var icon in attributeIcons)
			{
				if (icon.TextContent != null && icon.TextContent.Trim().EndsWith("・AI"))
				{
					isAiGenerated = true;
					break;
				}
			}

			// 作品情報のインスタンスを返す（キャッシュサーバの設定があれば取得結果を書き戻す）
			FanzaInfo info = new FanzaInfo(productId, title, circle, "d_", workType, isAiGenerated, imageUrl, sellDate, hasSellDate, scenarioArray, illustArray, voiceActor, genreArray);
			TryStoreToCache(info);
			return info;
		}

		/// <summary>
		/// キャッシュサーバから作品情報を取得する
		/// </summary>
		/// <param name="productId">作品ID（d_123456形式・小文字）</param>
		/// <returns>キャッシュされた作品情報。未キャッシュ・サーバ停止・設定なしの場合はnull</returns>
		private static FanzaInfo TryGetFromCache(string productId)
		{
			string cacheBase = CacheConfig.ServerUrl;
			if (cacheBase == null)
			{
				return null;
			}
			try
			{
				string json;
				using (var wc = new TimeoutWebClient())
				{
					wc.TimeoutMs = CacheConfig.TimeoutMs;
					wc.Encoding = Encoding.UTF8;
					json = wc.DownloadString(cacheBase + "/api/fanza/" + productId);
				}

				FanzaCacheJson data;
				var serializer = new DataContractJsonSerializer(typeof(FanzaCacheJson));
				using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
				{
					data = (FanzaCacheJson)serializer.ReadObject(ms);
				}
				if (data == null || string.IsNullOrEmpty(data.Title))
				{
					return null;
				}

				// 販売日はhasSellDate=falseなら「現在日時」というFanzaInfo本来の仕様に合わせる
				DateTime sellDate = DateTime.MinValue;
				bool hasSellDate = data.HasSellDate && DateTime.TryParse(data.SellDate, out sellDate);
				if (!hasSellDate)
				{
					sellDate = DateTime.Now;
				}

				return new FanzaInfo(productId, data.Title, data.Circle ?? string.Empty, "d_",
					data.WorkType ?? string.Empty, data.IsAiGenerated, data.ImageUrl ?? string.Empty,
					sellDate, hasSellDate,
					data.ScenarioWriter ?? new string[0], data.Illustrator ?? new string[0],
					data.VoiceActor ?? new string[0], data.Genre ?? new string[0]);
			}
			catch
			{
				// 未キャッシュ(404)・サーバ停止・解析失敗はすべてキャッシュミスとして直接取得に進む
				return null;
			}
		}

		/// <summary>
		/// スクレイプ結果をキャッシュサーバへ書き戻す（ベストエフォート。失敗しても呼び出し元へは影響させない）
		/// </summary>
		/// <param name="info">書き戻す作品情報</param>
		private static void TryStoreToCache(FanzaInfo info)
		{
			// 書き戻しはAPIキー必須（サーバ側で認証される。キー未設定なら送らない）
			string cacheBase = CacheConfig.ServerUrl;
			string apiKey = CacheConfig.ApiKey;
			if (cacheBase == null || apiKey == null)
			{
				return;
			}
			try
			{
				var data = new FanzaCacheJson
				{
					Title = info.Title,
					Circle = info.Circle,
					WorkType = info.WorkType,
					IsAiGenerated = info.IsAiGenerated,
					ImageUrl = info.ImageUrl,
					SellDate = info.SellDate.ToString("yyyy-MM-dd HH:mm:ss"),
					HasSellDate = info.HasSellDate,
					ScenarioWriter = info.ScenarioWriter,
					Illustrator = info.Illustrator,
					VoiceActor = info.VoiceActor,
					Genre = info.Genre
				};

				string json;
				var serializer = new DataContractJsonSerializer(typeof(FanzaCacheJson));
				using (var ms = new MemoryStream())
				{
					serializer.WriteObject(ms, data);
					json = Encoding.UTF8.GetString(ms.ToArray());
				}

				using (var wc = new TimeoutWebClient())
				{
					wc.TimeoutMs = CacheConfig.TimeoutMs;
					wc.Encoding = Encoding.UTF8;
					wc.Headers.Add(HttpRequestHeader.ContentType, "application/json");
					wc.Headers.Add("X-Api-Key", apiKey);
					wc.UploadString(cacheBase + "/api/fanza/" + info.ProductId, "POST", json);
				}
			}
			catch
			{
				// 書き戻し失敗は無視する（次回また直接取得すればよい）
			}
		}

		/// <summary>
		/// 入力されたテキストを作品ID形式に整形する
		/// </summary>
		/// <param name="rawText">FANZAのURLもしくは作品ID</param>
		/// <returns>抽出した作品ID（d_123456／d_aisoft3356形式・小文字）</returns>
		private static string TextAnalyze(string rawText)
		{
			// URLもしくはテキストからd_+英字レーベル(省略可)+数字の作品IDを抽出する（cidは小文字で扱う）
			// 例：d_123456、d_aisoft3356。英数字の直後のd_は誤検出（sound_01等）なので除外する
			Match match = Regex.Match(rawText, @"(?<![a-zA-Z0-9])d_([a-z]*\d+)", RegexOptions.IgnoreCase);
			if (!match.Success)
			{
				return string.Empty;
			}

			return "d_" + match.Groups[1].Value.ToLowerInvariant();
		}

		/// <summary>
		/// パンくずリストのJSON-LD（BreadcrumbList）から作品形式（カテゴリ名）を抽出する
		/// </summary>
		/// <param name="doc">パース済みHTMLドキュメント</param>
		/// <param name="circle">サークル名（この項目の次がカテゴリ）</param>
		/// <returns>カテゴリ名（例：「ボイス」）。取得できない場合は空文字</returns>
		/// <remarks>
		/// パンくずの構造：FANZA同人 > サークル一覧 > (サークル名) > (カテゴリ) > [シリーズ名] > (作品名)
		/// サークル名の次の項目をカテゴリとして採用し、サークル名が見つからない場合はposition=4にフォールバックする。
		/// </remarks>
		private static string ExtractBreadcrumbWorkType(AngleSharp.Html.Dom.IHtmlDocument doc, string circle)
		{
			var scripts = doc.QuerySelectorAll("script[type='application/ld+json']");
			foreach (var script in scripts)
			{
				string json = script.TextContent;
				if (json == null || !json.Contains("BreadcrumbList"))
				{
					continue;
				}

				// スクリプトは「//<![CDATA[ ... //]]>」で包まれているため、JSON本体（最初の{から最後の}まで）を切り出す
				int start = json.IndexOf('{');
				int end = json.LastIndexOf('}');
				if (start < 0 || end <= start)
				{
					continue;
				}
				json = json.Substring(start, end - start + 1);

				BreadcrumbJson breadcrumb;
				try
				{
					var serializer = new DataContractJsonSerializer(typeof(BreadcrumbJson));
					using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
					{
						breadcrumb = (BreadcrumbJson)serializer.ReadObject(ms);
					}
				}
				catch (SerializationException)
				{
					continue;
				}

				if (breadcrumb == null || breadcrumb.Items == null)
				{
					continue;
				}

				// サークル名の次の項目を探す（最後の項目=作品名は除く）
				for (int i = 0; i < breadcrumb.Items.Length - 1; i++)
				{
					if (!string.IsNullOrEmpty(circle) && breadcrumb.Items[i].GetName() == circle && i + 1 < breadcrumb.Items.Length - 1)
					{
						return breadcrumb.Items[i + 1].GetName();
					}
				}

				// フォールバック：position=4（FANZA同人 > サークル一覧 > サークル > カテゴリ）
				foreach (var item in breadcrumb.Items)
				{
					if (item.Position == 4)
					{
						return item.GetName();
					}
				}
			}
			return string.Empty;
		}

		/// <summary>
		/// 作品情報テーブルから指定ラベル行のリンクテキストを抽出する
		/// </summary>
		/// <param name="doc">パース済みHTMLドキュメント</param>
		/// <param name="label">行ラベル（声優・シナリオなど）</param>
		/// <returns>抽出したテキストの配列（行が存在しない場合は空配列）</returns>
		private static string[] ExtractRowNames(AngleSharp.Html.Dom.IHtmlDocument doc, string label)
		{
			var elements = doc.QuerySelectorAll("dt.informationList__ttl:contains('" + label + "') + dd a");
			// ※IHtmlCollectionのインデクサ・LengthはAngleSharpのバージョン間でシグネチャが変わるため、
			//   互換性のあるforeach(IEnumerable)経由で列挙する（1.0系ビルド→1.5系実行でも動作する）
			List<string> names = new List<string>();
			foreach (var element in elements)
			{
				names.Add(element.TextContent.Trim());
			}
			return names.ToArray();
		}
		#endregion

		#region JSON定義
		[DataContract]
		private class BreadcrumbJson
		{
			[DataMember(Name = "itemListElement")]
			public BreadcrumbItemJson[] Items { get; set; }
		}

		[DataContract]
		private class BreadcrumbItemJson
		{
			[DataMember(Name = "position")]
			public int Position { get; set; }
			// nameは「itemオブジェクト内」に入る形式（FANZA同人の実ページ）と直下に入る形式（schema.orgの別表記）の両対応
			[DataMember(Name = "name")]
			public string Name { get; set; }
			[DataMember(Name = "item")]
			public BreadcrumbItemBodyJson Item { get; set; }

			public string GetName()
			{
				if (!string.IsNullOrEmpty(Name)) return Name;
				if (Item != null && !string.IsNullOrEmpty(Item.Name)) return Item.Name;
				return string.Empty;
			}
		}

		[DataContract]
		private class BreadcrumbItemBodyJson
		{
			[DataMember(Name = "name")]
			public string Name { get; set; }
		}

		/// <summary>
		/// キャッシュサーバとの受け渡し形式（POSTで書き戻した内容がGETでそのまま返る）
		/// </summary>
		[DataContract]
		private class FanzaCacheJson
		{
			[DataMember(Name = "title")]
			public string Title { get; set; }
			[DataMember(Name = "circle")]
			public string Circle { get; set; }
			[DataMember(Name = "workType")]
			public string WorkType { get; set; }
			[DataMember(Name = "isAiGenerated")]
			public bool IsAiGenerated { get; set; }
			[DataMember(Name = "imageUrl")]
			public string ImageUrl { get; set; }
			[DataMember(Name = "sellDate")]
			public string SellDate { get; set; }
			[DataMember(Name = "hasSellDate")]
			public bool HasSellDate { get; set; }
			[DataMember(Name = "scenarioWriter")]
			public string[] ScenarioWriter { get; set; }
			[DataMember(Name = "illustrator")]
			public string[] Illustrator { get; set; }
			[DataMember(Name = "voiceActor")]
			public string[] VoiceActor { get; set; }
			[DataMember(Name = "genre")]
			public string[] Genre { get; set; }
		}
		#endregion
	}
}
