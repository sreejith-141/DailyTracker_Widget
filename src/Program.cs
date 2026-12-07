using System;
using System.Threading;
using System.Windows;

namespace DailyPulseWidget
{
    public static class Program
    {
        private const string MutexName = "Global\\DailyPulseWidget_SingleInstance_Mutex";
        private const string ShowEventName = "Global\\DailyPulseWidget_Show_Event";

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Signal existing instance to bring widget to front
                    try
                    {
                        using (EventWaitHandle showEvt = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            showEvt.Set();
                        }
                    }
                    catch
                    {
                    }
                    return;
                }

                EventWaitHandle wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                WidgetWindow window = new WidgetWindow();

                Thread wakeListener = new Thread(delegate()
                {
                    while (true)
                    {
                        wakeEvent.WaitOne();
                        if (app.Dispatcher != null)
                        {
                            app.Dispatcher.BeginInvoke(new Action(delegate
                            {
                                window.ShowAndFocus();
                            }));
                        }
                    }
                });
                wakeListener.IsBackground = true;
                wakeListener.Start();

                window.Show();
                app.Run();
            }
        }
    }
}
