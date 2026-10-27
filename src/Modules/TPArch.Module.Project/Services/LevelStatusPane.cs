using System;
using System.Windows.Forms;
using Autodesk.AutoCAD.Windows;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Ô "tầng đang vẽ" trên thanh trạng thái AutoCAD (spec docs/specs/project/working-level.md): luôn thấy khi đang vẽ, kể cả lúc palette ẩn.
    /// Bấm → menu chọn tầng / theo khung đang xem / thiết lập tầng. Chỉ đổi tầng đang vẽ (trong bộ nhớ), không ghi bản vẽ.
    /// </summary>
    internal sealed class LevelStatusPane : IDisposable
    {
        private readonly ProjectService _service;
        private readonly LevelViewFollower _follower;
        private readonly ICommandSender _commands;
        private Pane? _pane;

        public LevelStatusPane(ProjectService service, LevelViewFollower follower, ICommandSender commands)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _follower = follower ?? throw new ArgumentNullException(nameof(follower));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        /// <summary>Thêm ô vào thanh trạng thái (gọi khi AutoCAD đã sẵn sàng; lỗi → chỉ ghi log).</summary>
        public void Attach()
        {
            if (_pane != null)
            {
                return;
            }

            try
            {
                _pane = new Pane { Style = PaneStyles.Normal | PaneStyles.PopUp, ToolTipText = "Tầng đang vẽ — bấm để đổi", Visible = true };
                _pane.MouseDown += OnMouseDown;
                AcApp.StatusBar.Panes.Add(_pane);
                _service.Changed += OnChanged;
                _follower.FollowChanged += OnChanged;
                Refresh();
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không thêm được ô tầng đang vẽ vào thanh trạng thái.", ex);
                _pane = null;
            }
        }

        public void Dispose()
        {
            if (_pane is null)
            {
                return;
            }

            try
            {
                _service.Changed -= OnChanged;
                _follower.FollowChanged -= OnChanged;
                _pane.MouseDown -= OnMouseDown;
                AcApp.StatusBar.Panes.Remove(_pane);
                AcApp.StatusBar.Update();
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }

            _pane = null;
        }

        private void OnChanged(object? sender, EventArgs e) => Refresh();

        private void Refresh()
        {
            if (_pane is null)
            {
                return;
            }

            try
            {
                BuildingLevel? level = AcApp.DocumentManager.MdiActiveDocument is null ? null : _service.GetCurrent().CurrentLevel;
                _pane.Text = level is null ? "Tầng —" : $"{level.Name}  {ProjectRules.FormatCos(level.Elevation)}";
                _pane.ToolTipText = _follower.FollowView
                    ? "Tầng đang vẽ — tự theo khung mặt bằng đang xem. Bấm để đổi."
                    : "Tầng đang vẽ — chọn tay. Bấm để đổi.";
                AcApp.StatusBar.Update();
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi cập nhật ô tầng đang vẽ.", ex);
            }
        }

        private void OnMouseDown(object sender, StatusBarMouseDownEventArgs e)
        {
            if (_pane is null || AcApp.DocumentManager.MdiActiveDocument is null)
            {
                return;
            }

            try
            {
                ProjectModel project = _service.GetCurrent();
                var menu = new ContextMenuStrip();
                foreach ((string id, string name, string cos) in LevelChoices.TopDown(project.Levels))
                {
                    string levelId = id;
                    var item = new ToolStripMenuItem($"{name}\t{cos}") { Checked = levelId == project.CurrentLevelId };
                    item.Click += (s, a) => _service.SetWorkingLevel(levelId);
                    menu.Items.Add(item);
                }

                menu.Items.Add(new ToolStripSeparator());
                var follow = new ToolStripMenuItem("Theo khung đang xem") { Checked = _follower.FollowView };
                follow.Click += (s, a) => _follower.FollowView = !_follower.FollowView;
                menu.Items.Add(follow);
                var setup = new ToolStripMenuItem("Thiết lập tầng…");
                setup.Click += (s, a) => _commands.Send(ProjectCommandNames.LevelsForm);
                menu.Items.Add(setup);
                menu.Closed += (s, a) => menu.BeginInvoke(new Action(menu.Dispose));
                menu.Show(Cursor.Position);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi mở menu tầng đang vẽ.", ex);
            }
        }
    }
}
