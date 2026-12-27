//! The program around the page in ../../web. The page brings its own calendar and needs nothing from here,
//! so there are no commands that it could call.

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let builder = tauri::Builder::default();

    // Starting the app a second time shows the window that is already open.
    #[cfg(desktop)]
    let builder = builder
        .plugin(tauri_plugin_single_instance::init(|app, _arguments, _folder| show(app)))
        .plugin(tauri_plugin_window_state::Builder::default().build());

    builder
        .run(tauri::generate_context!())
        .expect("the window could not be opened");
}

#[cfg(desktop)]
fn show(app: &tauri::AppHandle) {
    use tauri::Manager;

    if let Some(window) = app.get_webview_window("main") {
        // Neither can fail in a way that somebody could do something about.
        let _ = window.unminimize();
        let _ = window.set_focus();
    }
}
