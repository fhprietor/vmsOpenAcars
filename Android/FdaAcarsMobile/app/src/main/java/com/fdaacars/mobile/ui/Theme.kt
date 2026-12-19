package com.fdaacars.mobile.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

private val CockpitColors = darkColorScheme(
    primary = Color(0xFF4FC3F7),
    onPrimary = Color(0xFF00232F),
    secondary = Color(0xFFFFB74D),
    background = Color(0xFF07131D),
    onBackground = Color(0xFFE6F1F7),
    surface = Color(0xFF0E2230),
    onSurface = Color(0xFFE6F1F7),
    surfaceVariant = Color(0xFF173444),
    onSurfaceVariant = Color(0xFFB8CEDB),
    error = Color(0xFFFF6B6B)
)

@Composable
fun FdaAcarsTheme(content: @Composable () -> Unit) {
    MaterialTheme(colorScheme = CockpitColors, content = content)
}
