using System.Runtime.InteropServices;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    enum FriendsView { Main, Create, Edit, Restore }
    FriendsView FriendView;

    void ShowFriends() {
        var heading = PageHeading("Friends");
        heading.Margin = new Padding(34,4,0,4);
        heading.Tag = "SettingsHeading";
        heading.AutoSize = false;
        heading.Height = 36;
        if (Tactical) heading.Paint += delegate(object sender,PaintEventArgs e) {
            int start = TextRenderer.MeasureText(heading.Text,heading.Font).Width + 14;
            if (heading.Width <= start) return;
            var line = new Rectangle(start,17,heading.Width - start,1);
            using (var fade = new LinearGradientBrush(line,BorderColor,Color.Transparent,0f))
                e.Graphics.FillRectangle(fade,line);
        };
        Pages.Controls.Add(heading);
        var subtitle = Copy("Manage your profile and saved friends.",10,Muted);
        subtitle.Margin = new Padding(34,0,0,16);
        Pages.Controls.Add(subtitle);
        if (FriendView != FriendsView.Main) { ShowFriendsEditor(); return; }

        bool hasProfile = !String.IsNullOrEmpty(Data.ProfileHandle);
        var card = FriendsCard(hasProfile ? 96 : 129);
        var avatar = new ProfileAvatar {
            Location = new Point(20,22), Size = new Size(52,52), BackColor = Color.Transparent,
            AccessibleName = T("Player avatar"),
            Initial = hasProfile ? ProfileAvatar.GetInitial(Data.PlayerName) : "",
            BadgeColor = hasProfile && Data.ProfileColour != null ? ColorTranslator.FromHtml(Data.ProfileColour) : Accent
        };
        if (hasProfile && !Offline) LoadFriendsAvatar(avatar,Data.ProfileAvatarUrl);
        var title = Copy(hasProfile ? Data.PlayerName : "Play with friends",12,Ink,true);
        title.Location = new Point(89,18);
        title.BackColor = Color.Transparent;
        var detail = Copy(hasProfile ? "@" + Data.ProfileHandle
            : "Create a PERSEUS profile to customize your identity and save friends.",10,Muted);
        detail.Location = new Point(89,43);
        detail.AutoSize = false;
        detail.BackColor = Color.Transparent;
        card.Controls.AddRange(new Control[] {avatar,title,detail});
        FlowLayoutPanel actions;
        if (hasProfile) {
            var edit = Action("Edit",delegate { ChangeFriendsView(FriendsView.Edit); });
            var more = Action("…",delegate {});
            more.AccessibleName = T("Profile options");
            var menu = new ContextMenuStrip();
            menu.Items.Add(T("Copy handle"),null,delegate {
                try { Clipboard.SetText("@" + Data.ProfileHandle); }
                catch (ExternalException ex) { Error(T("Could not copy the handle."),ex); }
            });
            menu.Items.Add(T("Copy recovery code"),null,delegate { CopyRecoveryCode(); });
            menu.Items.Add(T("Discord account"),null,delegate { DiscordLinkAction(false); });
            card.Disposed += delegate { menu.Dispose(); };
            more.Click += delegate { menu.Show(more,0,more.Height); };
            actions = Row(edit,more);
            var status = Copy("Local profile",9,Muted);
            status.Location = new Point(89,65);
            status.BackColor = Color.Transparent;
            card.Controls.Add(status);
            if (Data.ProfileColour != null) title.ForeColor = ColorTranslator.FromHtml(Data.ProfileColour);
        } else {
            DiscordFriendsAction = Action("Link Discord",delegate { DiscordLinkAction(false); });
            actions = Row(Action("Create profile",delegate { ChangeFriendsView(FriendsView.Create); },true),DiscordFriendsAction);
            RefreshDiscordLink();
            card.Controls.Add(FriendsLink("Already have a profile? Use a recovery code",new Point(89,96),
                delegate { ChangeFriendsView(FriendsView.Restore); }));
        }
        card.Controls.Add(actions);
        Action align = delegate {
            int actionsWidth = actions.PreferredSize.Width;
            bool stack = card.Width < 640;
            card.Height = hasProfile ? (stack ? 138 : 96) : (stack ? 169 : 129);
            actions.Location = new Point(Math.Max(20,card.Width - actionsWidth - 20),
                stack ? card.Height - 43 : (card.Height - actions.Height) / 2);
            detail.Size = new Size(Math.Max(120,Math.Min(550,(stack ? card.Width - 24 : actions.Left - 14) - 89)),
                hasProfile ? 22 : 46);
        };
        card.Resize += delegate { align(); };
        actions.SizeChanged += delegate { align(); };
        align();

        var contacts = (Data.FriendIds ?? "").Split(new[] {'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Where(value => value.StartsWith("@",StringComparison.Ordinal) && ValidHandle(value.Substring(1)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (HostedFeaturesEnabled && !Offline) ShowHostedFriends(hasProfile);
        else if (hasProfile || contacts.Count > 0) ShowFriendList(contacts,hasProfile);
    }

    void ChangeFriendsView(FriendsView view) { FriendView = view; ShowPage(); }

    Panel FriendsCard(int height) {
        var card = new SettingsTile(Tactical,Dark,NavyDark,true) {
            BackColor = Card, Size = new Size(440,height), Margin = new Padding(0,0,0,16)
        };
        Surface.Decorate(card,Tactical ? 3 : 15,BorderColor);
        Pages.Controls.Add(card);
        return card;
    }

    LinkLabel FriendsLink(string text,Point location,Action action) {
        var link = new LinkLabel { Text = T(text), AutoSize = true, BackColor = Color.Transparent,
            LinkColor = Muted, ActiveLinkColor = Accent, VisitedLinkColor = Muted, Location = location };
        link.LinkClicked += delegate { action(); };
        return link;
    }

    void ShowFriendList(List<string> contacts,bool hasProfile) {
        var row = new Panel { Height = 43, Margin = new Padding(0,0,0,17) };
        var editor = new TextBox { ForeColor = Ink, MaxLength = 33, AccessibleName = T("Add a friend by handle") };
        var frame = FrameInput(editor,260);
        SetFriendsHint(editor,"Add a friend by handle");
        var feedback = Copy("",9,Muted);
        feedback.BackColor = Color.Transparent;
        feedback.Location = new Point(0,43);
        Action add = delegate {
            string handle = editor.Text.Trim();
            if (handle.StartsWith("@",StringComparison.Ordinal)) handle = handle.Substring(1);
            string contact = "@" + handle;
            if (!ValidHandle(handle)) {
                feedback.Text = T("Enter a valid handle.");
            } else if (handle.Equals(Data.ProfileHandle,StringComparison.OrdinalIgnoreCase)) {
                feedback.Text = T("That is your own handle.");
            } else if (contacts.Contains(contact,StringComparer.OrdinalIgnoreCase)) {
                feedback.Text = T("This friend is already saved.");
            } else {
                contacts.Add(contact);
                if (SaveContacts(contacts)) { ShowPage(); return; }
                contacts.RemoveAt(contacts.Count - 1);
            }
            row.Height = 64;
            Fit();
        };
        var button = Action("Add",add,true);
        button.AutoSize = false;
        button.Size = new Size(70,36);
        if (hasProfile) {
            row.Controls.AddRange(new Control[] {frame,button,feedback});
            row.Resize += delegate {
                button.Left = row.Width - button.Width;
                frame.Width = Math.Max(100,button.Left - 8);
            };
            editor.KeyDown += delegate(object sender,KeyEventArgs e) {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                add();
            };
            Pages.Controls.Add(row);
        } else row.Dispose();
        if (contacts.Count == 0) {
            var empty = new Panel { Height = 102, BackColor = Card };
            var message = Copy("No friends yet. Add someone by handle.",10,Muted);
            message.Dock = DockStyle.Fill;
            message.AutoSize = false;
            message.TextAlign = ContentAlignment.MiddleCenter;
            empty.Controls.Add(message);
            empty.Paint += delegate(object sender,PaintEventArgs e) {
                if (empty.Width < 2) return;
                using (var pen = new Pen(BorderColor) { DashStyle = DashStyle.Dash })
                    e.Graphics.DrawRectangle(pen,0,0,empty.Width-1,empty.Height-1);
            };
            Pages.Controls.Add(empty);
        }
        foreach (string saved in contacts) {
            var contact = FriendsCard(56);
            var title = Copy(saved,11,Ink,true);
            title.Location = new Point(52,17);
            title.BackColor = Color.Transparent;
            var avatar = new ProfileAvatar { Location = new Point(12,11), Size = new Size(34,34), BackColor = Color.Transparent,
                Initial = ProfileAvatar.GetInitial(saved.Substring(1)),
                BadgeColor = Accent };
            var remove = Action("Remove",delegate {
                var remaining = contacts.Where(entry => entry != saved).ToList();
                if (SaveContacts(remaining)) ShowPage();
            });
            remove.Top = 10;
            contact.Resize += delegate { remove.Left = contact.Width - remove.Width - 12; };
            contact.Controls.AddRange(new Control[] {title,avatar,remove});
        }
    }

    static bool ValidHandle(string value) { return Regex.IsMatch(value ?? "",@"^[A-Za-z0-9_]{2,32}$"); }

    void SetFriendsHint(TextBox input,string hint) {
        input.HandleCreated += delegate { SendTextMessage(input.Handle,0x1501,IntPtr.Zero,T(hint)); };
    }

    TextBox FriendsField(Panel card,string label,string text,int y,int limit,string hint = null) {
        var caption = Copy(T(label).ToUpperInvariant(),9,Muted,true);
        caption.Location = new Point(22,y);
        caption.BackColor = Color.Transparent;
        var editor = new TextBox { Text = text ?? "", MaxLength = limit, ForeColor = Ink, AccessibleName = T(label) };
        if (hint != null) SetFriendsHint(editor,hint);
        var frame = FrameInput(editor,386);
        frame.SetBounds(22,y+21,Math.Max(100,card.Width-44),40);
        frame.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        card.Controls.AddRange(new Control[] {caption,frame});
        return editor;
    }

    void ShowFriendsEditor() {
        bool create = FriendView == FriendsView.Create;
        bool restore = FriendView == FriendsView.Restore;
        var card = FriendsCard(restore ? 235 : create ? 360 : 541);
        if (create || restore) card.Tag = "FriendsNarrowForm";
        if (create || restore) {
            var heading = Copy(restore ? "Restore your PERSEUS profile" : "Create your PERSEUS profile",12,Ink,true);
            heading.Location = new Point(22,23);
            heading.BackColor = Color.Transparent;
            card.Controls.Add(heading);
        }
        var feedback = Copy("",9,Muted);
        feedback.BackColor = Color.Transparent;
        var cancel = Action("Cancel",delegate { ChangeFriendsView(FriendsView.Main); });
        Button save;
        if (restore) {
            var code = FriendsField(card,"Recovery code","",67,4096);
            feedback.Location = new Point(22,132);
            save = Action("Restore",delegate {
                try {
                    var restored = new JavaScriptSerializer().Deserialize<string[]>(Encoding.UTF8.GetString(Convert.FromBase64String(code.Text.Trim())));
                    if (restored == null || (restored.Length != 5 && restored.Length != 6) || !SaveFriendsProfile(restored[0],restored[1],
                        restored[2],restored[3],restored[4],null))
                        feedback.Text = T("Enter a valid recovery code.");
                } catch (Exception) { feedback.Text = T("Enter a valid recovery code."); }
            },true);
        } else {
            var name = FriendsField(card,"Display name",Data.PlayerName,create ? 172 : 20,48,"Display name");
            var handle = FriendsField(card,"Handle",Data.ProfileHandle,create ? 83 : 94,32,"@ yourname");
            var help = Copy("2–32 characters. Use letters, numbers, or underscores.",9,Muted);
            help.Location = new Point(22,create ? 149 : 157);
            help.BackColor = Color.Transparent;
            card.Controls.Add(help);
            TextBox avatar = null, about = null;
            ComboBox games = null;
            Color colour = Data.ProfileColour == null ? Accent : ColorTranslator.FromHtml(Data.ProfileColour);
            if (!create) {
                avatar = FriendsField(card,"Avatar URL",Data.ProfileAvatarUrl,183,250,"https://…");
                about = FriendsField(card,"About me",Data.ProfileAbout,257,100,"A line about you");
                var gameLabel = Copy(T("Favourite game").ToUpperInvariant(),9,Muted,true);
                gameLabel.Location = new Point(22,331);
                games = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = TileColor, ForeColor = Ink };
                games.Items.AddRange(new object[] {T("None"),"Black Ops Cold War","Black Ops II"});
                games.SelectedIndex = Data.ProfileGame == "Black Ops Cold War" ? 1 : Data.ProfileGame == "Black Ops II" ? 2 : 0;
                games.SetBounds(22,352,card.Width-44,38);
                games.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                var colourLabel = Copy(T("Profile colour").ToUpperInvariant(),9,Muted,true);
                colourLabel.Location = new Point(22,391);
                var colourButton = new Button { Location = new Point(22,415), Size = new Size(43,30), BackColor = colour,
                    FlatStyle = FlatStyle.Flat, AccessibleName = T("Profile colour") };
                colourButton.Click += delegate {
                    using (var picker = new ColorDialog { Color = colour, FullOpen = true })
                        if (picker.ShowDialog(this) == DialogResult.OK) colourButton.BackColor = colour = picker.Color;
                };
                card.Controls.AddRange(new Control[] {gameLabel,games,colourLabel,colourButton});
            } else {
                var hint = Copy("Use your recovery code to move this profile to another PC.",9,Muted);
                hint.Location = new Point(22,239);
                hint.BackColor = Color.Transparent;
                card.Controls.Add(hint);
                card.Controls.Add(FriendsLink("Already have a profile? Use a recovery code",new Point(22,327),
                    delegate { ChangeFriendsView(FriendsView.Restore); }));
            }
            feedback.Location = new Point(22,create ? 260 : 452);
            save = Action(create ? "Create profile" : "Save",delegate {
                string avatarUrl = avatar == null ? null : avatar.Text.Trim();
                if (!String.IsNullOrEmpty(avatarUrl) && FriendsAvatarUri(avatarUrl) == null) {
                    feedback.Text = T("Use an HTTPS image URL from Discord, Imgur, or GitHub.");
                    return;
                }
                string hex = "#" + colour.ToArgb().ToString("X8").Substring(2);
                if (!SaveFriendsProfile(handle.Text.Trim(),name.Text.Trim(),about == null ? null : about.Text.Trim(),
                    games == null || games.SelectedIndex == 0 ? null : (string)games.SelectedItem,hex,avatarUrl))
                    feedback.Text = T("Enter a valid handle and display name.");
            },true);
        }
        int top = restore ? 174 : create ? 283 : 479;
        save.SetBounds(22,top,134,36);
        cancel.SetBounds(168,top,90,36);
        card.Controls.AddRange(new Control[] {feedback,save,cancel});
    }

    bool SaveFriendsProfile(string handle,string name,string about,string game,string colour,string avatar) {
        if (!ValidHandle(handle) || String.IsNullOrWhiteSpace(name) || name.Length > 48 ||
            (about != null && about.Length > 100) ||
            (game != null && game != "Black Ops Cold War" && game != "Black Ops II") ||
            !Regex.IsMatch(colour ?? "",@"^#[0-9a-fA-F]{6}$")) return false;
        var previous = new[] {Data.ProfileHandle,Data.PlayerName,Data.ProfileAbout,Data.ProfileGame,Data.ProfileColour,Data.ProfileAvatarUrl};
        Data.ProfileHandle = handle;
        Data.PlayerName = name;
        Data.ProfileAbout = about;
        Data.ProfileGame = game;
        Data.ProfileColour = colour;
        Data.ProfileAvatarUrl = avatar;
        if (Save()) { ChangeFriendsView(FriendsView.Main); return true; }
        Data.ProfileHandle = previous[0];
        Data.PlayerName = previous[1];
        Data.ProfileAbout = previous[2];
        Data.ProfileGame = previous[3];
        Data.ProfileColour = previous[4];
        Data.ProfileAvatarUrl = previous[5];
        return false;
    }

    void CopyRecoveryCode() {
        var profile = new[] {Data.ProfileHandle,Data.PlayerName,Data.ProfileAbout,Data.ProfileGame,Data.ProfileColour};
        string code = Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(profile)));
        try {
            Clipboard.SetText(code);
            MessageBox.Show(this,T("Recovery code copied."),Text,MessageBoxButtons.OK);
        } catch (Exception ex) { Error("Could not copy the recovery code.",ex); }
    }

    static Uri FriendsAvatarUri(string value) {
        Uri uri;
        if (!Uri.TryCreate(value,UriKind.Absolute,out uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
        return new[] {"cdn.discordapp.com","media.discordapp.net","i.imgur.com","avatars.githubusercontent.com"}
            .Contains(uri.Host,StringComparer.OrdinalIgnoreCase) ? uri : null;
    }

    async void LoadFriendsAvatar(ProfileAvatar avatar,string value) {
        var uri = FriendsAvatarUri(value);
        if (uri == null) return;
        try {
            var request = WebRequest.CreateHttp(uri);
            request.AllowAutoRedirect = false;
            using (var response = (HttpWebResponse)await request.GetResponseAsync()) {
                if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > 2097152) return;
                using (var stream = response.GetResponseStream())
                using (var bytes = new MemoryStream()) {
                    var buffer = new byte[16384];
                    int count;
                    while ((count = await stream.ReadAsync(buffer,0,buffer.Length)) > 0) {
                        if (bytes.Length + count > 2097152 || avatar.IsDisposed) return;
                        bytes.Write(buffer,0,count);
                    }
                    bytes.Position = 0;
                    using (var decoded = Image.FromStream(bytes,true,true)) {
                        if (!avatar.IsDisposed && decoded.Width <= 2048 && decoded.Height <= 2048)
                            avatar.SetCustomArtwork(new Bitmap(decoded,128,128));
                    }
                }
            }
        } catch (Exception ex) { DebugFriendsAvatar(ex); }
    }

    void DebugFriendsAvatar(Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
}
