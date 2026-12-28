using System;
using System.Text;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // Joining a race server (M7 6-a): its address and, when the room has one, its password; Enter connects from either
    // field. While there is a connection (MultiLaunch.Current) the page says so instead of showing the fields, and ESC
    // gives it up; once it has a seat in the server's waiting room, that page takes over (RoomPage). The address is remembered (GameSettings), the password never leaves this page but to the server it was
    // typed for: it is forgotten with the page, and once sent, as soon as the address is another server's. Only another race on
    // the same server brings it back (Fill). A
    // connection's end comes back through LobbyMenu, which shows the reason as this page's notice.
    public sealed class MultiPage : LobbyPage
    {
        public const int AddressRow = 0, PasswordRow = 1;
        private const int MaxAddressLength = 64;
        private const float FieldLeft = 170f;
        private static readonly string[] Labels = { "서버 주소", "암호" };
        private static readonly string[] Descriptions =
        {
            "레이스를 연 서버의 IP 주소.\n예: 192.168.0.10\n포트가 다르면 192.168.0.10:7790 처럼 적습니다.",
            "방에 암호가 있을 때만 넣습니다.\n없으면 비워 두세요.",
        };
        private static readonly string[] ControlNames = { "multi-address", "multi-password" };

        private readonly RaceCatalog catalog;
        // Why nobody can connect from this lobby at all; empty when one can.
        private string broken = "";
        private string address = "";
        private string password = "";
        // The server the password was last sent to; empty when it has been to none.
        private string sentTo = "";
        private GUIStyle field;
        // The highlighted field is to take the keyboard; kept until it has, since focus only moves between events.
        private bool wantsFocus = true;

        public MultiPage(LobbyContext context, RaceCatalog catalog)
            : base(context, LobbyMenu.Page.Multi, "MULTI RACE")
        {
            this.catalog = catalog;
        }

        // What the fields hold.
        public string Address
        {
            get => address;
            set
            {
                address = value ?? throw new ArgumentNullException(nameof(value));
                if (sentTo.Length > 0 && !(RaceAddress.TryParse(address, out RaceAddress server, out _) && server.ToString() == sentTo)) ForgetPassword();
            }
        }
        public string Password
        {
            get => password;
            set => password = value ?? throw new ArgumentNullException(nameof(value));
        }

        // What is shown while connecting; empty without a connection.
        public string Status => IsConnecting ? "접속하는 중" : "";

        private static bool IsConnecting => MultiLaunch.Current != null;

        public override string Breadcrumb => "MULTI RACE  /  CONNECT";
        public override string Help => IsConnecting ? "ESC  취소" : "↑ / ↓  선택      ENTER  접속      ESC  뒤로";
        public override bool TakesText => !IsConnecting;
        // A click puts the caret in a field; only Enter and the button connect.
        public override bool ClickChooses => false;

        // No rows while connecting: there is nothing to choose.
        public override int Count => IsConnecting ? 0 : Labels.Length;
        public override string Label(int row) => Labels[row];
        // Locked as long as what the fields hold cannot connect, whichever row is highlighted.
        public override bool IsLocked(int row) => Refusal().Length > 0;
        public override string LockedNotice => Refusal();
        public override string LockedTagAt(int row) => "입력 확인";
        public override string DescriptionTag => "CONNECT";
        public override string Description(int row) => IsConnecting ? "" : Descriptions[row];
        public override string DescriptionFoot(int row) => "다른 곳에서 쓰는 암호를 넣지 마세요.";

        public override void Opened(int highlight)
        {
            Address = Context.Settings.MultiAddress;
            wantsFocus = true;
            broken = "";
            string problem = null;
            if (catalog == null) problem = "LobbyMenu has no RaceCatalog";
            else if (!catalog.TryValidate(out string invalid)) problem = invalid;
            else if (MultiLaunch.Connector == null) problem = "ProtoHarness.Net has set no MultiLaunch.Connector";
            if (problem == null) return;
            broken = "이 게임에서는 멀티 레이스에 접속할 수 없습니다.";
            Debug.LogError("MultiPage: nobody can join a race from this lobby: " + problem + ".");
        }

        public override void Highlighted(int row) => wantsFocus = true;

        public override Step Confirm(int row)
        {
            if (IsConnecting) return Step.Stay;
            if (!RaceAddress.TryParse(address, out RaceAddress server, out string problem))
                throw new InvalidOperationException("MultiPage: confirmed with an address that does not read: " + problem);
            Context.Settings.SetMultiAddress(address.Trim());
            sentTo = password.Length == 0 ? "" : server.ToString();
            MultiLaunch.Connect(catalog, server, password.Length == 0 ? null : password);
            return Step.Stay;
        }

        // What the fields held when this server was joined before; password is null for none. The address stays as the player
        // typed it when it is the same one.
        public void Fill(in RaceAddress server, string password)
        {
            if (!RaceAddress.TryParse(address, out RaceAddress now, out _) || now.ToString() != server.ToString()) Address = server.ToString();
            Password = password ?? "";
        }

        // Gives the connection up first; the page is left only once there is none.
        public override Step Back()
        {
            IRaceConnection connection = MultiLaunch.Current;
            if (connection == null)
            {
                ForgetPassword();
                return Step.Open(LobbyMenu.Page.Main, MainPage.MultiRow);
            }
            connection.Leave();
            return Step.Stay;
        }

        private void ForgetPassword()
        {
            password = "";
            sentTo = "";
        }

        private string Refusal()
        {
            if (broken.Length > 0) return broken;
            if (!RaceAddress.TryParse(address, out _, out string problem)) return problem;
            return Encoding.UTF8.GetByteCount(password) > MultiLaunch.MaxPasswordBytes ? "암호가 너무 깁니다. 영문 32자, 한글 10자까지입니다." : "";
        }

        public override int DrawBody(LobbyView view, int cursor, float width, float height)
        {
            if (IsConnecting)
            {
                // The fields are gone from the screen, and with them the keyboard's focus.
                wantsFocus = true;
                var panel = new Rect(64, 238, 600, 156);
                NightUi.PanelCard(panel, view.Palette);
                GUI.Label(new Rect(panel.x + 34, panel.y + 26, panel.width - 68, 28), address, view.Small);
                GUI.Label(new Rect(panel.x, panel.y + 52, panel.width, 70), Status, view.EnterButton);
                return -1;
            }
            if (field == null) field = MakeFieldStyle(view);
            int chosen = -1;
            Event now = Event.current;
            // Tab goes to the other field here, so that the highlight goes with it.
            if (now.type == EventType.KeyDown && (now.keyCode == KeyCode.Tab || now.character == '\t'))
            {
                if (now.keyCode == KeyCode.Tab) chosen = 1 - cursor;
                now.Use();
            }
            // The skin's caret is white, as these cards are.
            GUISettings skin = GUI.skin.settings;
            Color caret = skin.cursorColor;
            skin.cursorColor = LobbyView.Ink;
            for (int row = 0; row < Labels.Length; row++)
            {
                Rect card = RowRect(row, Labels.Length, width, height);
                if (now.type == EventType.MouseDown && row != cursor && card.Contains(now.mousePosition)) chosen = row;
                Rect face = NightUi.Card(card, row == cursor ? NightUi.CardLook.Selected : NightUi.CardLook.Plain, palette: view.Palette);
                view.RowLabel(face, Labels[row], false);
                var text = new Rect(face.x + FieldLeft, face.y, face.width - FieldLeft - 26, face.height);
                GUI.SetNextControlName(ControlNames[row]);
                if (row == AddressRow)
                {
                    string typed = GUI.TextField(text, address, MaxAddressLength, field);
                    if (typed != address) Address = typed;
                }
                else password = GUI.PasswordField(text, password, '*', MultiLaunch.MaxPasswordBytes, field);
            }
            skin.cursorColor = caret;
            if (wantsFocus)
            {
                if (GUI.GetNameOfFocusedControl() == ControlNames[cursor]) wantsFocus = false;
                else GUI.FocusControl(ControlNames[cursor]);
            }
            return chosen;
        }

        // The description of the highlighted field and the connect button; nothing beside a connection's progress.
        public override bool DrawSide(LobbyView view, int cursor, float width, float height)
        {
            if (IsConnecting) return false;
            view.DrawDescription(this, cursor, width);
            var connect = new Rect(width - 484, height - 240, 420, 140);
            return NightUi.CardButton(connect, "접속   ENTER  →", view.EnterButton, NightUi.CardLook.Action, view.Palette);
        }

        private static GUIStyle MakeFieldStyle(LobbyView view)
        {
            var style = new GUIStyle(view.SettingValue)
            {
                fontSize = 24, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, wordWrap = false,
            };
            // A text field with the keyboard draws its focused state.
            Color text = style.normal.textColor;
            style.focused.textColor = style.active.textColor = style.hover.textColor = text;
            return style;
        }
    }
}
