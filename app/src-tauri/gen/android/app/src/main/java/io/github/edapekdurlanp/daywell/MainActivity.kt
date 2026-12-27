package io.github.edapekdurlanp.daywell

import android.graphics.Color
import android.os.Bundle
import androidx.activity.SystemBarStyle
import androidx.activity.enableEdgeToEdge
import androidx.webkit.WebViewCompat

/** The first version of the web view that tells the page which parts of it the bars of the phone cover. */
private const val KNOWS_SAFE_AREAS = 136

class MainActivity : TauriActivity() {
  override fun onCreate(savedInstanceState: Bundle?) {
    if (webViewVersion() >= KNOWS_SAFE_AREAS) {
      // The page is light, so the icons that the phone draws on it are dark, at night too.
      val bar = SystemBarStyle.light(Color.TRANSPARENT, Color.TRANSPARENT)
      enableEdgeToEdge(bar, bar)
    }

    super.onCreate(savedInstanceState)
  }

  private fun webViewVersion() =
    WebViewCompat.getCurrentWebViewPackage(this)?.versionName?.substringBefore('.')?.toIntOrNull() ?: 0
}
