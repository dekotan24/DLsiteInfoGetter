//
// CacheConfig／CacheClient：自前キャッシュサーバ連携（Ver.1.6）
//
// DLLと同じフォルダに設定ファイル「DLsiteInfoGetter.cache.json」がある場合のみ有効。
// 設定ファイルが無ければ従来通りDLsite/FANZAへ直接取得しに行く。
//
// 設定ファイルの例：
// {
//   "cacheServerUrl": "http://192.168.0.113:8500",
//   "timeoutMs": 3000,
//   "apiKey": "（FANZA情報の書き戻しに使うキー。省略時は書き戻し無効・参照のみ）"
// }
//
// キャッシュサーバが停止している場合や応答異常の場合は、自動的に直接取得へフォールバックする。
//

using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DLsiteInfoGetter
{
	/// <summary>
	/// キャッシュサーバ設定（DLL隣接の設定ファイルから遅延読み込み）
	/// </summary>
	internal static class CacheConfig
	{
		public const string ConfigFileName = "DLsiteInfoGetter.cache.json";
		private const int DefaultTimeoutMs = 3000;

		private static readonly object _lock = new object();
		private static bool _loaded;
		private static string _serverUrl;
		private static string _apiKey;
		private static int _timeoutMs = DefaultTimeoutMs;

		/// <summary>
		/// キャッシュサーバのベースURL（末尾スラッシュなし）。設定ファイルが無い／不正な場合はnull＝キャッシュ無効
		/// </summary>
		public static string ServerUrl
		{
			get { EnsureLoaded(); return _serverUrl; }
		}

		/// <summary>
		/// 書き込み(POST)用APIキー。未設定の場合はnull＝書き戻し無効
		/// </summary>
		public static string ApiKey
		{
			get { EnsureLoaded(); return _apiKey; }
		}

		/// <summary>
		/// キャッシュサーバへのタイムアウト（ミリ秒）
		/// </summary>
		public static int TimeoutMs
		{
			get { EnsureLoaded(); return _timeoutMs; }
		}

		private static void EnsureLoaded()
		{
			if (_loaded)
			{
				return;
			}
			lock (_lock)
			{
				if (_loaded)
				{
					return;
				}
				try
				{
					Load();
				}
				catch
				{
					// 設定ファイルの不備でライブラリ本体の動作を止めない（キャッシュ無効として続行）
					_serverUrl = null;
				}
				_loaded = true;
			}
		}

		private static void Load()
		{
			string path = GetConfigPath();
			if (path == null || !File.Exists(path))
			{
				return;
			}

			string text = File.ReadAllText(path, Encoding.UTF8);
			ConfigJson config;
			var serializer = new DataContractJsonSerializer(typeof(ConfigJson));
			using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(text)))
			{
				config = (ConfigJson)serializer.ReadObject(ms);
			}

			if (config == null || string.IsNullOrEmpty(config.CacheServerUrl))
			{
				return;
			}
			string url = config.CacheServerUrl.Trim().TrimEnd('/');
			if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
				&& !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			_serverUrl = url;
			if (!string.IsNullOrEmpty(config.ApiKey))
			{
				_apiKey = config.ApiKey.Trim();
			}
			if (config.TimeoutMs > 0)
			{
				_timeoutMs = config.TimeoutMs;
			}
		}

		private static string GetConfigPath()
		{
			string dir = null;
			try
			{
				// 通常はDLLの場所。単一ファイル発行等でLocationが空になる場合は実行ディレクトリにフォールバック
				string location = Assembly.GetExecutingAssembly().Location;
				if (!string.IsNullOrEmpty(location))
				{
					dir = Path.GetDirectoryName(location);
				}
			}
			catch
			{
				// dir = null のまま
			}
			if (string.IsNullOrEmpty(dir))
			{
				dir = AppContext.BaseDirectory;
			}
			if (string.IsNullOrEmpty(dir))
			{
				return null;
			}
			return Path.Combine(dir, ConfigFileName);
		}

		[DataContract]
		private class ConfigJson
		{
			[DataMember(Name = "cacheServerUrl")]
			public string CacheServerUrl { get; set; }
			[DataMember(Name = "timeoutMs")]
			public int TimeoutMs { get; set; }
			[DataMember(Name = "apiKey")]
			public string ApiKey { get; set; }
		}
	}

	/// <summary>
	/// タイムアウト指定可能なWebClient（キャッシュサーバ停止時に長時間待たないため）
	/// </summary>
	internal class TimeoutWebClient : WebClient
	{
		public int TimeoutMs { get; set; }

		protected override WebRequest GetWebRequest(Uri address)
		{
			WebRequest request = base.GetWebRequest(address);
			if (request != null && TimeoutMs > 0)
			{
				request.Timeout = TimeoutMs;
			}
			return request;
		}
	}
}
