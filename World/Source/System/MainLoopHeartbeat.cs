using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Server
{
	internal sealed class MainLoopHeartbeat
	{
		internal const int IntervalMilliseconds = 5000;
		private readonly string m_Path;
		private readonly string m_TemporaryPath;
		private readonly string m_Instance;
		private readonly Stopwatch m_Clock = Stopwatch.StartNew();
		private long m_NextWrite;
		private long m_Sequence;
		private bool m_WriteFailed;

		internal MainLoopHeartbeat(string path, int processId)
		{
			m_Path = path;
			string pid = processId.ToString(CultureInfo.InvariantCulture);
			m_Instance = pid + " " + Guid.NewGuid().ToString("N");
			m_TemporaryPath = path + "." + pid + ".tmp";
		}

		internal void Pulse()
		{
			long now = m_Clock.ElapsedMilliseconds;
			if (now < m_NextWrite)
				return;

			m_NextWrite = now + IntervalMilliseconds;
			try
			{
				File.WriteAllText(m_TemporaryPath, m_Instance + " " + (++m_Sequence).ToString(CultureInfo.InvariantCulture) + "\n");
				if (File.Exists(m_Path))
					File.Replace(m_TemporaryPath, m_Path, null);
				else
					File.Move(m_TemporaryPath, m_Path);
				m_WriteFailed = false;
			}
			catch (IOException e)
			{
				ReportWriteFailure(e);
			}
			catch (UnauthorizedAccessException e)
			{
				ReportWriteFailure(e);
			}
			catch (ArgumentException e)
			{
				ReportWriteFailure(e);
			}
			catch (NotSupportedException e)
			{
				ReportWriteFailure(e);
			}
		}

		private void ReportWriteFailure(Exception error)
		{
			if (!m_WriteFailed)
				Console.Error.WriteLine("[Watchdog] Could not update heartbeat {0}: {1}", m_Path, error.Message);
			m_WriteFailed = true;
		}
	}
}
