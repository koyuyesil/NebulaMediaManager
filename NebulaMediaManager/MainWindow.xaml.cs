using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using MediaInfoLib;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using NebulaMediaManager.MediaInfoDLL;
using MetaBrainz;
using System.Collections.ObjectModel;

namespace NebulaMediaManager
{
    internal class MyData
    {
        public string Filename { get; set; }
        public string Output { get; set; }
        public int Progress { get; set; }
        public string Path { get; set; }
    }
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private string[] files;
        private ObservableCollection<MyData> _items;

        public MainWindow()
        {
            InitializeComponent();
            _items = new ObservableCollection<MyData>();

        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {


            OpenFileDialog browse = new OpenFileDialog
            {
                Title = "QCN Dosyası Seçiniz...",
                //Filter = "QPST NV Memory Files (*.qcn)|*.qcn|QPST NV Memory Files XML Format (*.xqcn)|*.xqcn",
                //FilterIndex = 1,
                //InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                RestoreDirectory = true,
                CheckFileExists = true,
                Multiselect = true,
                ReadOnlyChecked = false
            };

            if (browse.ShowDialog() == true)
            {
                //TABAN FONKS
                files = browse.FileNames;
                foreach (string file in files)
                {
                    var mi = new MediaInfo();
                    mi.Open(file);

                    var videoInfo = new VideoInfo(mi);
                    var audioInfo = new AudioInfo(mi);
                    mi.Close();
                    string vcd = "copy";
                    string acd = "copy";
                   
                    if (videoInfo.Codec.ToUpper()!="AVC")
                    {
                        vcd = "libx264";
                    }
                    if (audioInfo.Codec.ToUpper()!="AAC" )
                    {
                        acd = "aac";
                    }
                    

                    

                    

                    string dir = Path.GetDirectoryName(file);
                    string name = Path.GetFileNameWithoutExtension(file);
                    string fil = string.Format("\"{0}\"", Path.GetFullPath(file));
                    string rnd = string.Format("\"[{0}-{1}x{2}-{3}]{4}.mp4\"", videoInfo.Codec, videoInfo.Width, videoInfo.Heigth, audioInfo.Codec, name); ;
                    string cmd = "ffmpeg.exe";
                    string param = "-progress block.txt -i " + fil + " -c:v "+vcd+" -c:a "+acd+" " + rnd;
                    Process.Start(cmd, param);



                    //process = new Process
                    //{
                    //    StartInfo = new ProcessStartInfo
                    //    {
                    //        FileName = cmd,
                    //        Arguments = param,
                    //        UseShellExecute = false,
                    //        RedirectStandardOutput = false,
                    //        CreateNoWindow = false,
                    //        RedirectStandardError = true
                    //    },
                    //    EnableRaisingEvents = true
                    //};

                    //process.OutputDataReceived += this.HandleOutputData;
                    //process.ErrorDataReceived += this.HandleErrorData;
                    //process.Start();
                    _items.Add(new MyData() { Filename = name, Output= Path.GetFileNameWithoutExtension(rnd), Progress = 25, Path = file });
                }
                DataView1.ItemsSource = _items;
                DataView.ItemsSource = _items;


            }
        }

        //private void HandleOutputData(object sender, DataReceivedEventArgs e)
        //{
        //    // The new data is contained in e.Data
        //    //MyProgressViewer.Update(e.Data);
        //    this.tblLogs.Text += e.Data;
        //}

        //private void HandleErrorData(object sender, DataReceivedEventArgs e)
        //{
        //    // The new data is contained in e.Data
        //    //MyProgressViewer.Update(e.Data);
        //    this.tblLogs.Text += e.Data;

        //    // Additional error handling here.
        //}


    }
}
