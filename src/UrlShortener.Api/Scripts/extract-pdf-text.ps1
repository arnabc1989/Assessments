# extract-pdf-text.ps1
# Utility script to extract text content from the assignment PDF for reference.
param(
    [string]$PdfPath = "$PSScriptRoot\..\.github\instructions\Assignment Agentic-Proficient Software Engineer.pdf",
    [string]$OutputPath = "$PSScriptRoot\..\.github\instructions\Assignment-Agentic-Proficient-Software-Engineer.txt"
)

if (-not (Test-Path $PdfPath)) {
    Write-Warning "PDF not found at $PdfPath"
    exit 1
}

Write-Host "This script requires a PDF text extraction library (e.g. iTextSharp, PdfPig)."
Write-Host "Source PDF: $PdfPath"
Write-Host "Intended output: $OutputPath"
