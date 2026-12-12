# Run in Git Bash from Receiver~. ANDROID_TOOLS: a folder with jdk/<any JDK 17+>, platforms/android-11/android.jar and build-tools/android-14/lib/d8.jar
set -e; T=${ANDROID_TOOLS:?set ANDROID_TOOLS first, see the line above}; J=$(ls -d $T/jdk/*); export PATH="$(cygpath -u "$J")/bin:$PATH"; A=$T/platforms/android-11/android.jar; O=$(cygpath -m "$(mktemp -d)")
javac -nowarn -Xlint:-options --release 8 -encoding UTF-8 -cp $A -d $O Stream.java
java -cp $T/build-tools/android-14/lib/d8.jar com.android.tools.r8.D8 --release --min-api 30 --lib $A --output $O/stream.zip $(ls $O/*.class); cp $O/stream.zip stream.jar; cp stream.jar ../Assets/StreamingAssets/接收端/stream.jar; ls -la stream.jar
