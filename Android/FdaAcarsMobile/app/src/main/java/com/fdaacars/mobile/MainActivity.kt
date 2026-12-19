package com.fdaacars.mobile

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import com.fdaacars.mobile.ui.FdaAcarsTheme
import com.fdaacars.mobile.ui.MobileApp

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            FdaAcarsTheme {
                MobileApp()
            }
        }
    }
}
