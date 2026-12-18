import platform
import shlex
import subprocess
import xml.etree.ElementTree as ET
import os
from tester import call
    
os.chdir("Amethyst")
call("dotnet publish --configuration Release --output dist")
os.chdir("..")
call("python scripts/linux_package.py")
