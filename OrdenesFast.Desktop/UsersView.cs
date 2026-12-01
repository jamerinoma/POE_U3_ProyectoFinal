using OrdenesFast.Contracts;

namespace OrdenesFast.Desktop;

public sealed class UsersView:UserControl
{
    private readonly MainForm _main;
    private readonly DataGridView _grid=Theme.Grid();
    public UsersView(MainForm main)
    {
        _main=main;BackColor=Theme.Surface;
        var bar=Theme.Row(58);
        var add=Theme.Button("Nuevo usuario",true,155);var edit=Theme.Button("Editar usuario",false,150);
        var refresh=Theme.Button("Actualizar",false,125);
        var reset=Theme.Button("Restablecer clave",false,165);
        bar.Controls.Add(add);bar.Controls.Add(edit);bar.Controls.Add(reset);bar.Controls.Add(refresh);
        Controls.Add(_grid);Controls.Add(bar);
        add.Click+=async (_,_)=>
        {
            using var dlg=new UserDialog();if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            await _main.Run(async()=>{await _main.Api.Post<ServerMessage>("api/users",dlg.CreateValue);await RefreshDataAsync();});
        };
        edit.Click+=async (_,_)=>
        {
            if(_grid.CurrentRow?.DataBoundItem is not UserOut selected){Theme.Info("Selecciona un usuario.");return;}
            using var dlg=new UserDialog(selected);if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            await _main.Run(async()=>{await _main.Api.Put<ServerMessage>($"api/users/{selected.IdUsuario}",dlg.EditValue);await RefreshDataAsync();});
        };
        reset.Click+=async (_,_)=>
        {
            if(_grid.CurrentRow?.DataBoundItem is not UserOut selected){Theme.Info("Selecciona un usuario.");return;}
            using var dlg=new ResetPasswordDialog();if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            await _main.Run(async()=>
            {
                await _main.Api.Post<ServerMessage>($"api/users/{selected.IdUsuario}/reset",new UserReset{ClaveTemporal=dlg.NewPassword});
                Theme.Info("Clave temporal actualizada. Informa al usuario por un canal privado.");await RefreshDataAsync();
            });
        };
        refresh.Click+=async (_,_)=>await RefreshDataAsync();Load+=async (_,_)=>await RefreshDataAsync();
    }
    private async Task RefreshDataAsync()=>await _main.Run(async()=>
    {
        _grid.DataSource=await _main.Api.Get<List<UserOut>>("api/users");Theme.Columns(_grid);
    });
}
public sealed class UserDialog:Form
{
    private readonly UserOut? _existing;
    private readonly TextBox _user=Theme.Input(300),_name=Theme.Input(300),_password=Theme.Input(300);
    private readonly ComboBox _role=Theme.Combo(300);
    private readonly CheckBox _active=new(){Text="Usuario activo",AutoSize=true,Checked=true};
    public UserSave CreateValue=>new(){Usuario=_user.Text.Trim(),Nombre=_name.Text.Trim(),Rol=_role.SelectedItem?.ToString()??"MESERO",Clave=_password.Text};
    public UserEdit EditValue=>new(){Nombre=_name.Text.Trim(),Rol=_role.SelectedItem?.ToString()??"MESERO",Activo=_active.Checked};
    public UserDialog(UserOut? existing=null)
    {
        _existing=existing;Text=existing is null?"Registrar usuario":"Editar usuario";
        Width=420;Height=existing is null?480:390;StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;BackColor=Theme.Surface;
        var p=CategoryDialog.Stack();Controls.Add(p);
        if(existing is null){p.Controls.Add(Theme.Label("Cuenta de acceso",10,true));p.Controls.Add(_user);}
        p.Controls.Add(Theme.Label("Nombre completo",10,true));p.Controls.Add(_name);
        p.Controls.Add(Theme.Label("Rol",10,true));_role.Items.AddRange(new object[]{"ADMIN","MESERO","COCINA","CAJERO"});p.Controls.Add(_role);
        if(existing is null)
        {
            p.Controls.Add(Theme.Label("Contraseña inicial (mínimo 10 caracteres)",10,true));
            _password.UseSystemPasswordChar=true;p.Controls.Add(_password);
        }
        else p.Controls.Add(_active);
        var save=Theme.Button("Guardar",true,300);p.Controls.Add(save);
        _name.Text=existing?.Nombre??"";_role.SelectedItem=existing?.Rol??"MESERO";_active.Checked=existing?.Activo??true;
        save.Click+=(_,_)=>
        {
            if(_name.Text.Trim().Length<3||(existing is null&&(_user.Text.Trim().Length<3||_password.Text.Length<10)))
            {Theme.Info("Completa los datos requeridos; la contraseña inicial necesita 10 caracteres.");return;}
            DialogResult=DialogResult.OK;
        };
    }
}

public sealed class ResetPasswordDialog:Form
{
    private readonly TextBox _password=Theme.Input(290);
    public string NewPassword=>_password.Text;
    public ResetPasswordDialog()
    {
        Text="Restablecer contraseña";Width=390;Height=220;StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;BackColor=Theme.Surface;
        var col=CategoryDialog.Stack();Controls.Add(col);
        col.Controls.Add(Theme.Label("Nueva clave temporal (mínimo 10 caracteres)",10,true));
        _password.UseSystemPasswordChar=true;col.Controls.Add(_password);
        var save=Theme.Button("Restablecer",true,290);col.Controls.Add(save);
        save.Click+=(_,_)=>{if(_password.Text.Length<10){Theme.Info("La clave debe tener 10 caracteres o más.");return;}DialogResult=DialogResult.OK;};
    }
}
