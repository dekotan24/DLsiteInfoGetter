//
// DLsiteInfoGetter：DLsiteから情報を取得するライブラリ
//
// 作者：小倉照孤（Ogura Deko）
// バージョン：Ver.1.6
// メール：apps★fanet.work
// Webサイト：https://fanet.work （日本限定）
//
// Ver.1.0：初回リリース
// Ver.1.1：-
// Ver.1.2：値の返却方法の変更
// Ver.1.3：販売日、シナリオ、イラスト、声優、ジャンルに対応
// Ver.1.4：情報取得をHTMLスクレイピングからproduct.json APIに移行（AI生成作品(aix)などの新レイアウト作品に対応）
// Ver.1.4.1：販売日の取得成否を示すHasSellDateプロパティを追加
// Ver.1.5：作品形式（WorkType/WorkTypeString）プロパティを追加（例：SOU/ボイス・ASMR、MOV/動画）
// Ver.1.5.1：サイトID（SiteId）とAI生成作品判定（IsAiGenerated）を追加
// Ver.1.5.2：FanzaInfoで404以外のWebException（一時的な障害）をArgumentExceptionに丸めず伝播するよう修正
// Ver.1.6：自前キャッシュサーバ連携を追加（DLL隣接のDLsiteInfoGetter.cache.jsonがある場合のみ有効。
//          DLsiteはキャッシュサーバ優先＋直接取得フォールバック、FANZAはキャッシュ参照＋取得結果の書き戻し）
// Ver.1.7：取得項目を大幅追加（かな表記・サークルID・年齢/対象区分・作品カテゴリ・ファイル形式/容量・
//          ページ数・シリーズ・紹介文・サンプル画像・音楽/作者/その他クリエイター・ジャンル詳細）。
//          product.jsonのパース拡張のため、キャッシュサーバ経由/DLsite直接取得のどちらでも同じ項目が取れる
// Ver.1.7.1：AngleSharpを1.0.4→1.5.1に更新（CVE-2026-54570・CVSS 6.9のHTML属性値エスケープ不備を修正）。
//            PageNumberの取得不具合を修正（ボイス作品等でpage_numberに"MP3同梱"のような文字列が
//            返るとint?変換に失敗していた問題。string型で受けるよう変更）
//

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
	/// <summary>
	/// ジャンルの詳細情報（Ver.1.7）
	/// </summary>
	public class DLsiteGenre
	{
		/// <summary>ジャンルID（DLsite共通のID）</summary>
		public int Id { get; private set; }
		/// <summary>ジャンル名（例：「中出し」）</summary>
		public string Name { get; private set; }
		/// <summary>検索用の値（DLsiteの検索URLに使われる文字列）</summary>
		public string SearchVal { get; private set; }

		internal DLsiteGenre(int id, string name, string searchVal)
		{
			Id = id;
			Name = name;
			SearchVal = searchVal;
		}
	}

	public class DLsiteInfo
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
		/// 作品形式のコード（例：SOU=ボイス・ASMR、MOV=動画、RPG=ロールプレイング。取得できない場合は空文字）
		/// </summary>
		public string WorkType { get; private set; }
		/// <summary>
		/// 作品形式の表示名（例：「ボイス・ASMR」「動画」。取得できない場合は空文字）
		/// </summary>
		public string WorkTypeString { get; private set; }
		/// <summary>
		/// 作品が属するサイトのID（例：maniax=同人、pro=商業、aix=AI生成作品。取得できない場合は空文字）
		/// </summary>
		public string SiteId { get; private set; }
		/// <summary>
		/// AI生成作品かどうか（aixセクションの作品、またはoptionsにAIGフラグを持つ作品）
		/// </summary>
		public bool IsAiGenerated { get; private set; }
		/// <summary>
		/// 作品画像のURL
		/// </summary>
		public string ImageUrl { get; private set; }
		/// <summary>
		/// 販売日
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

		/* Ver.1.7 追加項目（未取得時はstring=空文字、配列=空配列、数値=0、PageNumber=null） */

		/// <summary>
		/// 作品名のかな表記（例：「イセカイエヌティーアール…」）
		/// </summary>
		public string WorkNameKana { get; private set; }
		/// <summary>
		/// サークル・メーカーのID（例：RG01067106）。名前の表記ゆれに依存しないグルーピングに使える
		/// </summary>
		public string MakerId { get; private set; }
		/// <summary>
		/// 作品カテゴリ（例：doujin=同人、com=商業）
		/// </summary>
		public string WorkCategory { get; private set; }
		/// <summary>
		/// 年齢区分のコード（1=全年齢、2=R-15、3=18禁）
		/// </summary>
		public int AgeCategory { get; private set; }
		/// <summary>
		/// 年齢区分の文字列（例：all / r15 / adult）
		/// </summary>
		public string AgeCategoryString { get; private set; }
		/// <summary>
		/// 対象性別のコード（product.jsonのsex_categoryの生値。値の意味はDLsite非公開のため参考情報）
		/// </summary>
		public int SexCategory { get; private set; }
		/// <summary>
		/// BL作品かどうか（product.jsonのis_blの生値）
		/// </summary>
		public bool IsBl { get; private set; }
		/// <summary>
		/// TL作品かどうか（product.jsonのis_tlの生値。※実データ上は男性向け作品でもtrueが返る
		/// ことが多く、判別に使えない可能性がある。参考情報として扱うこと）
		/// </summary>
		public bool IsTl { get; private set; }
		/// <summary>
		/// ファイル形式の表示名（例：「WAV」「APK」「JPEG」）
		/// </summary>
		public string FileTypeString { get; private set; }
		/// <summary>
		/// 作品ファイルの合計サイズ（バイト。取得できない場合は0）
		/// </summary>
		public long ContentsFileSize { get; private set; }
		/// <summary>
		/// ページ数（漫画・CG集など。ページ数の概念がない作品はnull）
		/// </summary>
		public int? PageNumber { get; private set; }
		/// <summary>
		/// シリーズID（シリーズに属さない作品は空文字）
		/// </summary>
		public string SeriesId { get; private set; }
		/// <summary>
		/// シリーズ名（シリーズに属さない作品は空文字）
		/// </summary>
		public string SeriesName { get; private set; }
		/// <summary>
		/// 短い紹介文
		/// </summary>
		public string IntroS { get; private set; }
		/// <summary>
		/// サンプル画像のURL（表示順）
		/// </summary>
		public string[] ImageSamples { get; private set; }
		/// <summary>
		/// 音楽
		/// </summary>
		public string[] MusicComposer { get; private set; }
		/// <summary>
		/// 作者
		/// </summary>
		public string[] Author { get; private set; }
		/// <summary>
		/// その他のクリエイター
		/// </summary>
		public string[] OtherCreators { get; private set; }
		/// <summary>
		/// ジャンルの詳細（ID・名前・検索用値）。名前だけでよい場合はGenreを使う
		/// </summary>
		public DLsiteGenre[] GenreDetails { get; private set; }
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
		/// <param name="voiceActor">声優</param>
		/// <param name="sellDate">販売日</param>
		/// <param name="genre">ジャンル</param>
		private DLsiteInfo(string productId, string title, string circle, string productType, string workType, string workTypeString, string siteId, bool isAiGenerated, string imageUrl, DateTime sellDate, bool hasSellDate, string[] scenarioWriter, string[] illustrator, string[] voiceActor, string[] genre)
		{
			ProductId = productId;
			Title = title;
			Circle = circle;
			ProductType = productType;
			WorkType = workType;
			WorkTypeString = workTypeString;
			SiteId = siteId;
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
		/// <param name="target">DLsiteのURLもしくは作品ID</param>
		/// <returns>検索結果</returns>
		/// <exception cref="ArgumentException"></exception>
		public static DLsiteInfo GetInfo(string target)
		{

			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
			// 入力されたテキストを作品ID形式に整形する
			string productId = TextAnalyze(target);

			if (string.IsNullOrEmpty(productId))
			{
				throw new ArgumentException("入力されたテキストが作品ID形式ではありません。");
			}

			// 作品情報を取得する（キャッシュサーバの設定があれば先にそちらを参照する）
			string json = DownloadProductJson(productId);

			// JSONをパースする（存在しない作品IDの場合は空配列が返る）
			ProductJson[] products;
			try
			{
				products = DeserializeJson(json);
			}
			catch (SerializationException ex)
			{
				throw new ArgumentException("作品情報の解析に失敗しました。作品ID: " + productId, ex);
			}
			if (products == null || products.Length == 0)
			{
				throw new ArgumentException("作品情報が見つかりませんでした。作品ID: " + productId);
			}

			return BuildInfo(products[0], productId);
		}

		/// <summary>
		/// 複数の作品情報をまとめて取得する（Ver.1.7）。
		/// キャッシュサーバ設定時はバッチAPI（/api/works）で一括参照し、未キャッシュ分のみ1件ずつ取得する。
		/// 設定なしの場合は全件1件ずつ取得する（この場合はGetInfoのループと等価）。
		/// </summary>
		/// <param name="targets">DLsiteのURLもしくは作品IDのリスト</param>
		/// <returns>作品IDをキーとするディクショナリ。見つからなかった作品・ID形式でない入力は含まれない</returns>
		public static Dictionary<string, DLsiteInfo> GetInfoBulk(IEnumerable<string> targets)
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

			// 入力を作品IDに正規化して重複を除く
			var ids = new List<string>();
			var seen = new HashSet<string>();
			foreach (string target in targets)
			{
				string productId = TextAnalyze(target ?? string.Empty);
				if (!string.IsNullOrEmpty(productId) && seen.Add(productId))
				{
					ids.Add(productId);
				}
			}

			var results = new Dictionary<string, DLsiteInfo>();

			// キャッシュサーバのバッチAPIで一括参照する（100件ずつ。サーバ障害時は個別取得へフォールバック）
			string cacheBase = CacheConfig.ServerUrl;
			if (cacheBase != null && ids.Count > 1)
			{
				const int chunkSize = 100;
				for (int offset = 0; offset < ids.Count; offset += chunkSize)
				{
					int count = Math.Min(chunkSize, ids.Count - offset);
					string joined = string.Join(",", ids.GetRange(offset, count).ToArray());
					try
					{
						string json;
						using (var wc = new TimeoutWebClient())
						{
							wc.TimeoutMs = CacheConfig.TimeoutMs;
							wc.Encoding = Encoding.UTF8;
							// キーがあれば未キャッシュ分をサーバ側プリフェッチキューに積んでもらう（次回呼び出しで揃う）
							string url = cacheBase + "/api/works?ids=" + joined;
							if (CacheConfig.ApiKey != null)
							{
								url += "&queue=1";
								wc.Headers.Add("X-Api-Key", CacheConfig.ApiKey);
							}
							json = wc.DownloadString(url);
						}
						var serializer = new DataContractJsonSerializer(typeof(WorksResponseJson));
						WorksResponseJson response;
						using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
						{
							response = (WorksResponseJson)serializer.ReadObject(ms);
						}
						if (response != null && response.Found != null)
						{
							foreach (ProductJson product in response.Found)
							{
								string workno = (product.Workno ?? string.Empty).ToUpper();
								if (workno.Length >= 2 && !results.ContainsKey(workno))
								{
									results[workno] = BuildInfo(product, workno);
								}
							}
						}
					}
					catch (WebException)
					{
						break;  // サーバ停止時は以降のチャンクも諦めて個別取得に任せる
					}
					catch (SerializationException)
					{
						break;
					}
				}
			}

			// バッチで取れなかった分は1件ずつ取得する（存在しない作品はスキップ）
			foreach (string productId in ids)
			{
				if (results.ContainsKey(productId))
				{
					continue;
				}
				try
				{
					results[productId] = GetInfo(productId);
				}
				catch (ArgumentException)
				{
					// 作品が存在しない → 結果に含めない
				}
			}
			return results;
		}

		/// <summary>
		/// product.jsonの1作品ぶんからDLsiteInfoを組み立てる
		/// </summary>
		/// <param name="product">product.jsonの要素</param>
		/// <param name="productId">作品ID</param>
		/// <returns>作品情報</returns>
		private static DLsiteInfo BuildInfo(ProductJson product, string productId)
		{
			// 作品種別を判定する
			string productType = productId.Substring(0, 2);

			/* 値確定 */
			string title = product.WorkName ?? string.Empty;
			string circle = product.MakerName ?? string.Empty;
			string workType = product.WorkType ?? string.Empty;
			string workTypeString = product.WorkTypeString ?? string.Empty;

			// AI生成作品の判定（aixセクション所属、またはoptionsにAIGフラグ）
			string siteId = product.SiteId ?? string.Empty;
			string options = product.Options ?? string.Empty;
			bool isAiGenerated = siteId == "aix"
				|| Regex.IsMatch(options, @"(^|#)AIG(#|$)");

			// 画像URL（プロトコル相対形式「//img.dlsite.jp/...」で返るためhttpsを補完する）
			string imageUrl = product.ImageMain != null ? product.ImageMain.Url : null;
			if (!string.IsNullOrEmpty(imageUrl) && imageUrl.StartsWith("//"))
			{
				imageUrl = "https:" + imageUrl;
			}
			imageUrl = imageUrl ?? string.Empty;

			// 販売日（例：「2026-06-03 00:00:00」。取得できない場合は現在日時とし、HasSellDateをfalseにする）
			DateTime sellDate;
			bool hasSellDate = DateTime.TryParse(product.RegistDate, out sellDate);
			if (!hasSellDate)
			{
				sellDate = DateTime.Now;
			}

			// シナリオ・イラスト・声優・音楽・作者・その他（該当なしの作品ではキー自体が存在しない）
			string[] scenarioArray = ExtractNames(product.Creaters != null ? product.Creaters.ScenarioBy : null);
			string[] illustArray = ExtractNames(product.Creaters != null ? product.Creaters.IllustBy : null);
			string[] voiceActor = ExtractNames(product.Creaters != null ? product.Creaters.VoiceBy : null);
			string[] musicArray = ExtractNames(product.Creaters != null ? product.Creaters.MusicBy : null);
			string[] authorArray = ExtractNames(product.Creaters != null ? product.Creaters.CreatedBy : null);
			string[] othersArray = ExtractNames(product.Creaters != null ? product.Creaters.OtherBy : null);

			// ジャンル（名前配列と詳細配列の両方を作る）
			GenreJson[] genresJson = product.Genres ?? new GenreJson[0];
			string[] genreArray = new string[genresJson.Length];
			DLsiteGenre[] genreDetails = new DLsiteGenre[genresJson.Length];
			for (int i = 0; i < genresJson.Length; i++)
			{
				genreArray[i] = genresJson[i].Name ?? string.Empty;
				genreDetails[i] = new DLsiteGenre(genresJson[i].Id, genresJson[i].Name ?? string.Empty, genresJson[i].SearchVal ?? string.Empty);
			}

			// ページ数（数値として解釈できない場合＝ページ数の概念がない作品はnull）
			int? pageNumber = null;
			int pageNumberValue;
			if (product.PageNumber != null && int.TryParse(product.PageNumber, out pageNumberValue))
			{
				pageNumber = pageNumberValue;
			}

			// サンプル画像URL（プロトコル相対形式のためhttpsを補完する）
			SampleJson[] samplesJson = product.ImageSamples ?? new SampleJson[0];
			var sampleList = new System.Collections.Generic.List<string>(samplesJson.Length);
			for (int i = 0; i < samplesJson.Length; i++)
			{
				string sampleUrl = samplesJson[i] != null ? samplesJson[i].Url : null;
				if (string.IsNullOrEmpty(sampleUrl))
				{
					continue;
				}
				if (sampleUrl.StartsWith("//"))
				{
					sampleUrl = "https:" + sampleUrl;
				}
				sampleList.Add(sampleUrl);
			}

			// 作品情報のインスタンスを返す（Ver.1.7追加項目はイニシャライザで設定）
			return new DLsiteInfo(productId, title, circle, productType, workType, workTypeString, siteId, isAiGenerated, imageUrl, sellDate, hasSellDate, scenarioArray, illustArray, voiceActor, genreArray)
			{
				WorkNameKana = product.WorkNameKana ?? string.Empty,
				MakerId = product.MakerId ?? string.Empty,
				WorkCategory = product.WorkCategory ?? string.Empty,
				AgeCategory = product.AgeCategory,
				AgeCategoryString = product.AgeCategoryString ?? string.Empty,
				SexCategory = product.SexCategory,
				IsBl = product.IsBl,
				IsTl = product.IsTl,
				FileTypeString = product.FileTypeString ?? string.Empty,
				ContentsFileSize = product.ContentsFileSize,
				PageNumber = pageNumber,
				SeriesId = product.SeriesId ?? string.Empty,
				SeriesName = product.SeriesName ?? string.Empty,
				IntroS = product.IntroS ?? string.Empty,
				ImageSamples = sampleList.ToArray(),
				MusicComposer = musicArray,
				Author = authorArray,
				OtherCreators = othersArray,
				GenreDetails = genreDetails
			};
		}

		/// <summary>
		/// product.jsonを取得する。キャッシュサーバの設定（DLL隣接のDLsiteInfoGetter.cache.json）が
		/// ある場合は先にキャッシュサーバへ問い合わせ、失敗時はDLsiteへ直接取得しにいく
		/// </summary>
		/// <param name="productId">作品ID</param>
		/// <returns>product.jsonのレスポンス文字列</returns>
		private static string DownloadProductJson(string productId)
		{
			// キャッシュサーバはDLsite互換のパス・レスポンス形式を提供する（ベースURLの差し替えのみ）
			const string apiPath = "/maniax/api/=/product.json?workno=";

			string cacheBase = CacheConfig.ServerUrl;
			if (cacheBase != null)
			{
				try
				{
					using (var wc = new TimeoutWebClient())
					{
						wc.TimeoutMs = CacheConfig.TimeoutMs;
						wc.Encoding = Encoding.UTF8;
						wc.Headers.Add(HttpRequestHeader.UserAgent, "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
						return wc.DownloadString(cacheBase + apiPath + productId);
					}
				}
				catch (WebException)
				{
					// キャッシュサーバ停止・オリジン障害(502)等はDLsiteへの直接取得にフォールバック
				}
			}

			using (WebClient wc = new WebClient())
			{
				wc.Encoding = Encoding.UTF8;
				wc.Headers.Add(HttpRequestHeader.UserAgent, "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
				return wc.DownloadString("https://www.dlsite.com" + apiPath + productId);
			}
		}

		/// <summary>
		/// 入力されたテキストを作品ID形式に整形する
		/// </summary>
		/// <param name="rawText">DLsiteのURLもしくは作品ID</param>
		/// <returns>抽出した作品ID</returns>
		private static string TextAnalyze(string rawText)
		{
			string upperText = rawText.ToUpper();

			// URLから一番最初のRJもしくはVJなどの作品種別+数字（6桁以上）を抽出する
			Match match = Regex.Match(upperText, @"(RJ|VJ|RE|VE|BJ|AJ)[0-9]{6,}");
			if (!match.Success)
			{
				return string.Empty;
			}

			// 抽出した文字列を作品IDとして返す
			string productId = match.Value;

			return productId;
		}

		/// <summary>
		/// product.jsonのレスポンスをパースする
		/// </summary>
		/// <param name="json">JSON文字列</param>
		/// <returns>作品情報の配列</returns>
		private static ProductJson[] DeserializeJson(string json)
		{
			// page_numberはマンガ・CG集では数値（ページ数）が返るが、ボイス作品等では
			// "MP3同梱"のような説明文字列が返ることがある。ProductJson.PageNumberはstring型で
			// 受けるため、数値リテラルのpage_numberは事前に文字列へ変換しておく
			json = Regex.Replace(json, "\"page_number\":(\\d+)", "\"page_number\":\"$1\"");

			var serializer = new DataContractJsonSerializer(typeof(ProductJson[]));
			using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
			{
				return (ProductJson[])serializer.ReadObject(ms);
			}
		}

		/// <summary>
		/// name要素の配列からnameのみを抽出する
		/// </summary>
		/// <param name="items">name要素の配列</param>
		/// <returns>nameの配列（引数がnullの場合は空配列）</returns>
		private static string[] ExtractNames(NameJson[] items)
		{
			if (items == null)
			{
				return new string[0];
			}
			string[] names = new string[items.Length];
			for (int i = 0; i < items.Length; i++)
			{
				names[i] = items[i].Name ?? string.Empty;
			}
			return names;
		}
		#endregion

		#region JSON定義
		[DataContract]
		private class ProductJson
		{
			[DataMember(Name = "workno")]
			public string Workno { get; set; }
			[DataMember(Name = "work_name")]
			public string WorkName { get; set; }
			[DataMember(Name = "work_name_kana")]
			public string WorkNameKana { get; set; }
			[DataMember(Name = "maker_id")]
			public string MakerId { get; set; }
			[DataMember(Name = "maker_name")]
			public string MakerName { get; set; }
			[DataMember(Name = "work_type")]
			public string WorkType { get; set; }
			[DataMember(Name = "work_type_string")]
			public string WorkTypeString { get; set; }
			[DataMember(Name = "work_category")]
			public string WorkCategory { get; set; }
			[DataMember(Name = "site_id")]
			public string SiteId { get; set; }
			[DataMember(Name = "options")]
			public string Options { get; set; }
			[DataMember(Name = "age_category")]
			public int AgeCategory { get; set; }
			[DataMember(Name = "age_category_string")]
			public string AgeCategoryString { get; set; }
			[DataMember(Name = "sex_category")]
			public int SexCategory { get; set; }
			[DataMember(Name = "is_bl")]
			public bool IsBl { get; set; }
			[DataMember(Name = "is_tl")]
			public bool IsTl { get; set; }
			[DataMember(Name = "regist_date")]
			public string RegistDate { get; set; }
			[DataMember(Name = "file_type_string")]
			public string FileTypeString { get; set; }
			[DataMember(Name = "contents_file_size")]
			public long ContentsFileSize { get; set; }
			[DataMember(Name = "page_number")]
			public string PageNumber { get; set; }
			[DataMember(Name = "series_id")]
			public string SeriesId { get; set; }
			[DataMember(Name = "series_name")]
			public string SeriesName { get; set; }
			[DataMember(Name = "intro_s")]
			public string IntroS { get; set; }
			[DataMember(Name = "image_main")]
			public ImageJson ImageMain { get; set; }
			[DataMember(Name = "image_samples")]
			public SampleJson[] ImageSamples { get; set; }
			[DataMember(Name = "creaters")]
			public CreatersJson Creaters { get; set; }
			[DataMember(Name = "genres")]
			public GenreJson[] Genres { get; set; }
		}

		[DataContract]
		private class ImageJson
		{
			[DataMember(Name = "url")]
			public string Url { get; set; }
		}

		[DataContract]
		private class CreatersJson
		{
			[DataMember(Name = "scenario_by")]
			public NameJson[] ScenarioBy { get; set; }
			[DataMember(Name = "illust_by")]
			public NameJson[] IllustBy { get; set; }
			[DataMember(Name = "voice_by")]
			public NameJson[] VoiceBy { get; set; }
			[DataMember(Name = "music_by")]
			public NameJson[] MusicBy { get; set; }
			[DataMember(Name = "created_by")]
			public NameJson[] CreatedBy { get; set; }
			[DataMember(Name = "other_by")]
			public NameJson[] OtherBy { get; set; }
		}

		[DataContract]
		private class GenreJson
		{
			[DataMember(Name = "id")]
			public int Id { get; set; }
			[DataMember(Name = "name")]
			public string Name { get; set; }
			[DataMember(Name = "search_val")]
			public string SearchVal { get; set; }
		}

		[DataContract]
		private class SampleJson
		{
			[DataMember(Name = "url")]
			public string Url { get; set; }
		}

		[DataContract]
		private class WorksResponseJson
		{
			[DataMember(Name = "found")]
			public ProductJson[] Found { get; set; }
			[DataMember(Name = "missing")]
			public string[] Missing { get; set; }
			[DataMember(Name = "not_found")]
			public string[] NotFound { get; set; }
		}

		[DataContract]
		private class NameJson
		{
			[DataMember(Name = "name")]
			public string Name { get; set; }
		}
		#endregion
	}
}
