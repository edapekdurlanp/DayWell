package io.github.edapekdurlanp.daywell

import android.graphics.Color
import android.os.Bundle
import android.view.View
import android.webkit.JavascriptInterface
import android.webkit.WebView
import androidx.activity.SystemBarStyle
import androidx.activity.enableEdgeToEdge
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsCompat.Type
import androidx.webkit.WebViewCompat

/** The first version of the web view that tells the page what the bars and the keyboard of the phone cover. */
private const val KNOWS_SAFE_AREAS = 139

private val LIGHT_SHADE = Color.argb(0xe6, 0xff, 0xff, 0xff)
private val DARK_SHADE = Color.argb(0x80, 0x1b, 0x1b, 0x1b)

class MainActivity : TauriActivity() {
  override fun onCreate(savedInstanceState: Bundle?) {
    // The page has only one look, so the bars do not turn dark at night either.
    enableEdgeToEdge(
      SystemBarStyle.light(Color.TRANSPARENT, Color.TRANSPARENT),
      SystemBarStyle.auto(LIGHT_SHADE, DARK_SHADE) { false },
    )
    super.onCreate(savedInstanceState)
  }

  override fun onWebViewCreate(webView: WebView) {
    if (webViewVersion() >= KNOWS_SAFE_AREAS) {
      webView.addJavascriptInterface(StatusBar(), "DayWellStatusBar")
    } else {
      keepPageBetweenBars()
    }
  }

  private fun keepPageBetweenBars() {
    ViewCompat.setOnApplyWindowInsetsListener(findViewById<View>(android.R.id.content)) { content, insets ->
      val covered = insets.getInsets(Type.systemBars() or Type.displayCutout() or Type.ime())
      content.setPadding(covered.left, covered.top, covered.right, covered.bottom)
      WindowInsetsCompat.CONSUMED
    }
  }

  private fun webViewVersion() =
    WebViewCompat.getCurrentWebViewPackage(this)?.versionName?.substringBefore('.')?.toIntOrNull() ?: 0

  /** The page knows which color the user has chosen, and the clock and the battery stand on it. */
  private inner class StatusBar {
    @JavascriptInterface
    fun setDark(isDark: Boolean) = runOnUiThread {
      WindowCompat.getInsetsController(window, window.decorView).isAppearanceLightStatusBars = !isDark
    }
  }
}
