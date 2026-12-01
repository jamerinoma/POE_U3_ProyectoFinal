using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class LoginForm:Form
{
    private readonly ApiClient _api=new();
    private readonly TextBox _usuario=Theme.Input(290),_clave=Theme.Input(290);
    private readonly Button _entrar=Theme.Button("Ingresar",true,290);
    public LoginForm()
    {
        Text="OrdenesFast | Acceso";Width=920;Height=545;MinimumSize=new Size(830,510);
        StartPosition=FormStartPosition.CenterScreen;Font=Theme.Font();BackColor=Color.White;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,53));
        Controls.Add(layout);
        var cover=new Panel{Dock=DockStyle.Fill,BackColor=Theme.Navy};layout.Controls.Add(cover,0,0);
        var carousel=new FoodCarousel{Dock=DockStyle.Fill};cover.Controls.Add(carousel);
        var right=new Panel{Dock=DockStyle.Fill,Padding=new Padding(45,64,22,20)};layout.Controls.Add(right,1,0);
        var col=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};right.Controls.Add(col);
        var title=Theme.Label("Bienvenido",24,true);col.Controls.Add(title);
        var caption=Theme.Label("Ingresa con tu cuenta autorizada.",10,false,Theme.Muted);col.Controls.Add(caption);
        col.Controls.Add(new Panel{Height=24,Width=290});
        col.Controls.Add(Theme.Label("Usuario",10,true)); col.Controls.Add(_usuario);
        col.Controls.Add(Theme.Label("Contraseña",10,true));_clave.UseSystemPasswordChar=true;col.Controls.Add(_clave);
        col.Controls.Add(new Panel{Height=10,Width=280}); col.Controls.Add(_entrar);
        _clave.KeyDown+=async (_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Login();}};
        _entrar.Click+=async (_,_)=>await Login();
        Shown+=(_,_)=>_usuario.Focus();
    }
    private async Task Login()
    {
        _entrar.Enabled=false;
        try
        {
            var session=await _api.Login(_usuario.Text.Trim(),_clave.Text);
            if(session.DebeCambiarClave)
            {
                using var dialog=new ChangePasswordForm(true);
                if(dialog.ShowDialog(this)==DialogResult.OK)
                {
                    await _api.Post<ServerMessage>("api/auth/password",new ChangePasswordIn{Actual=dialog.Actual,Nueva=dialog.Nueva});
                    Theme.Info("Contraseña actualizada. Inicia sesión con la nueva clave.");
                    _clave.Clear();
                }
                return;
            }
            Hide();
            using var main=new MainForm(_api,session);
            main.ShowDialog(this);
            if(main.LogoutRequested)
            {
                _clave.Clear();
                Show();
                Activate();
                _usuario.Focus();
            }
            else Close();
        }
        catch(Exception ex){Theme.Fail(ex);}
        finally{_entrar.Enabled=true;}
    }
}

public sealed class ChangePasswordForm : Form
{
    private readonly TextBox _actual=Theme.Input(325),_nueva=Theme.Input(325),_confirmar=Theme.Input(325);
    public string Actual=>_actual.Text;
    public string Nueva=>_nueva.Text;
    public ChangePasswordForm(bool mandatory=false)
    {
        Text=mandatory?"Cambio de contraseña inicial":"Cambiar contraseña";
        Width=495;Height=505;StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        BackColor=Theme.Surface;Font=Theme.Font();
        var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(34,22,34,20)};
        foreach(var h in new[]{50,36,44,36,44,36,44,64})outer.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        Controls.Add(outer);
        var heading=Theme.Label(mandatory?"Establece tu nueva contraseña":"Actualiza tu contraseña",15,true);
        heading.Dock=DockStyle.Fill;heading.AutoSize=false;heading.TextAlign=ContentAlignment.MiddleLeft;
        outer.Controls.Add(heading,0,0);
        outer.Controls.Add(Theme.Label("Contraseña actual",10,true),0,1);
        _actual.Dock=DockStyle.Fill;_actual.UseSystemPasswordChar=true;outer.Controls.Add(_actual,0,2);
        outer.Controls.Add(Theme.Label("Nueva contraseña (mínimo 10 caracteres)",10,true),0,3);
        _nueva.Dock=DockStyle.Fill;_nueva.UseSystemPasswordChar=true;outer.Controls.Add(_nueva,0,4);
        outer.Controls.Add(Theme.Label("Confirmar contraseña",10,true),0,5);
        _confirmar.Dock=DockStyle.Fill;_confirmar.UseSystemPasswordChar=true;outer.Controls.Add(_confirmar,0,6);
        var save=Theme.Button("Guardar contraseña",true,325);
        save.Dock=DockStyle.Fill;outer.Controls.Add(save,0,7);
        AcceptButton=save;
        save.Click+=(_,_)=>
        {
            if(_nueva.Text.Length<10||_nueva.Text!=_confirmar.Text||_actual.Text.Length==0)
            {Theme.Info("Revisa la contraseña actual y que la nueva tenga al menos 10 caracteres y coincida.");return;}
            DialogResult=DialogResult.OK;Close();
        };
    }
}
