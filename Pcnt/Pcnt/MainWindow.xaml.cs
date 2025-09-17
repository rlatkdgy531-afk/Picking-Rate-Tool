using System.Windows;
using System.Windows.Input;

namespace Pcnt
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            if (DataContext == null)
                DataContext = new MainViewModel();

            // 처음 표시될 때 포커스 확보
            Loaded += (_, __) =>
            {
                Activate();
                Focus();
                Keyboard.Focus(this);
            };

            // 길게 누른 키로 연속 카운트 방지하려면 주석 해제
            // PreviewKeyDown += (_, e) => { if (e.IsRepeat) e.Handled = true; };
        }

        // XAML: Loaded="Window_Loaded"
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // 초기화 필요 시 여기에
        }

        // XAML: Closing="Window_Closing"
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 종료 전 확인/정리 로직이 있으면 여기에
        }

        // XAML: MouseDown="Window_MouseDown"  (필요 시 XAML에도 추가)
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try { DragMove(); } catch { /* 무시 */ }
            }
        }

        // XAML: Click="CloseBtn_Click"
        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        // 필요 없으면 삭제해도 되는 예시 핸들러
        private void Button_Click(object sender, RoutedEventArgs e)
        {
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {

        }

        private void Button_Click_2(object sender, RoutedEventArgs e)
        {

        }
    }
}
